import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../../Environments/Environment';
import {
    PHOTO_CRYPTO_ITERATIONS,
    PhotoCryptoService,
    PhotoVaultPayload,
} from '../data/photo-crypto.service';
import { PHOTO_KEY_STORE, PhotoKeyStore, StoredPhotoKeyRecord } from '../data/photo-key-storage';
import { ProgressPhotosStore } from './progress-photos.store';

const vaultUrl = `${environment.apiUrl}/bodymetrics/photos/vault`;

class FakePhotoKeyStore implements PhotoKeyStore {
    record: StoredPhotoKeyRecord | null = null;
    async load() {
        return this.record;
    }
    async save(record: StoredPhotoKeyRecord) {
        this.record = record;
    }
    async clear() {
        this.record = null;
    }
}

describe('ProgressPhotosStore', () => {
    let store: ProgressPhotosStore;
    let crypto: PhotoCryptoService;
    let backend: HttpTestingController;
    let keyStore: FakePhotoKeyStore;

    beforeEach(() => {
        keyStore = new FakePhotoKeyStore();
        TestBed.configureTestingModule({
            providers: [
                provideHttpClient(),
                provideHttpClientTesting(),
                { provide: PHOTO_KEY_STORE, useValue: keyStore },
                { provide: PHOTO_CRYPTO_ITERATIONS, useValue: 1_000 },
            ],
        });
        store = TestBed.inject(ProgressPhotosStore);
        crypto = TestBed.inject(PhotoCryptoService);
        backend = TestBed.inject(HttpTestingController);
    });

    afterEach(() => backend.verify());

    it('enters no-vault state on 404 and wipes any stale device key', async () => {
        // Seed a stale local key as if another device had reset the vault
        await crypto.createVault('stale-pass');
        expect(keyStore.record).not.toBeNull();

        const initPromise = store.init();
        backend.expectOne(vaultUrl).flush(null, { status: 404, statusText: 'Not Found' });
        await initPromise;

        expect(store.status()).toBe('no-vault');
        expect(store.vault()).toBeNull();
        expect(keyStore.record).toBeNull();
        expect(crypto.isUnlocked()).toBe(false);
    });

    it('creates a vault on the server and unlocks, and rolls back the local key if POST fails', async () => {
        const initPromise = store.init();
        backend.expectOne(vaultUrl).flush(null, { status: 404, statusText: 'Not Found' });
        await initPromise;

        // First attempt: server fails -> local key must be rolled back
        const failedPromise = store.createVault('mi-password-123');
        await new Promise((r) => setTimeout(r, 20));
        backend.expectOne(vaultUrl).flush(null, { status: 500, statusText: 'Error' });
        expect(await failedPromise).toBe(false);
        expect(store.status()).toBe('no-vault');
        expect(keyStore.record).toBeNull();
        expect(store.error()).not.toBeNull();

        // Second attempt: server succeeds -> unlocked
        const okPromise = store.createVault('mi-password-123');
        await new Promise((r) => setTimeout(r, 20));
        const req = backend.expectOne(vaultUrl);
        expect(req.request.method).toBe('POST');
        req.flush({ id: 'vault-1' });

        expect(await okPromise).toBe(true);
        expect(store.status()).toBe('unlocked');
        expect(keyStore.record).not.toBeNull();
    });

    it('restores directly to unlocked when device already has a valid key, or locked when absent', async () => {
        const payload = await crypto.createVault('clave-valida');
        const serverVault = { ...payload, createdAt: '2026-12-10T10:00:00Z', updatedAt: '2026-12-10T10:00:00Z' };

        // Same device with key persisted
        const initUnlocked = store.init(true);
        backend.expectOne(vaultUrl).flush(serverVault);
        await initUnlocked;
        expect(store.status()).toBe('unlocked');

        // Wipe local key to simulate a fresh device
        await crypto.clearLocalKey();
        const initLocked = store.init(true);
        backend.expectOne(vaultUrl).flush(serverVault);
        await initLocked;
        expect(store.status()).toBe('locked');

        // Wrong password keeps it locked with friendly error
        expect(await store.unlock('equivocada')).toBe(false);
        expect(store.status()).toBe('locked');
        expect(store.error()).toContain('Contraseña incorrecta');

        // Correct password unlocks
        expect(await store.unlock('clave-valida')).toBe(true);
        expect(store.status()).toBe('unlocked');
    });

    it('rotates the vault password via PUT and resets destructively via DELETE', async () => {
        const payload: PhotoVaultPayload = await crypto.createVault('clave-actual');
        const serverVault = { ...payload, createdAt: '2026-12-10T10:00:00Z', updatedAt: '2026-12-10T10:00:00Z' };

        const initPromise = store.init(true);
        backend.expectOne(vaultUrl).flush(serverVault);
        await initPromise;

        // Wrong current password never sends PUT
        expect(await store.changePassword('otra-clave', 'nueva-clave-123')).toBe(false);
        expect(store.error()).toContain('contraseña actual');

        // Valid change sends PUT
        const changePromise = store.changePassword('clave-actual', 'nueva-clave-123');
        await new Promise((r) => setTimeout(r, 30));
        const putReq = backend.expectOne(vaultUrl);
        expect(putReq.request.method).toBe('PUT');
        putReq.flush(null, { status: 204, statusText: 'No Content' });
        expect(await changePromise).toBe(true);
        expect(store.vault()?.salt).not.toBe(payload.salt);

        // Reset vault calls DELETE and returns to no-vault
        const resetPromise = store.resetVault();
        const deleteReq = backend.expectOne(vaultUrl);
        expect(deleteReq.request.method).toBe('DELETE');
        deleteReq.flush(null, { status: 204, statusText: 'No Content' });
        expect(await resetPromise).toBe(true);
        expect(store.status()).toBe('no-vault');
        expect(keyStore.record).toBeNull();
    });
});
