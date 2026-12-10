import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { vi } from 'vitest';
import { environment } from '../../../../Environments/Environment';
import {
    PHOTO_CRYPTO_ITERATIONS,
    PhotoCryptoService,
    PhotoVaultPayload,
} from '../data/photo-crypto.service';
import { PHOTO_KEY_STORE, PhotoKeyStore, StoredPhotoKeyRecord } from '../data/photo-key-storage';
import { PHOTO_PROCESSOR } from '../data/photo-processing';
import { buildTakenAtUtc } from '../UI/photos-panel/photo-utils';
import { ProgressPhotosStore } from './progress-photos.store';

const photosUrl = `${environment.apiUrl}/bodymetrics/photos`;
const vaultUrl = `${photosUrl}/vault`;
const firstPageUrl = `${photosUrl}?skip=0&take=10`;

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

const emptyHistory = { sessions: [], totalSessions: 0, hasMore: false };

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
                {
                    provide: PHOTO_PROCESSOR,
                    useValue: async () => ({
                        thumb: new Blob([new Uint8Array(64)], { type: 'image/webp' }),
                        view: new Blob([new Uint8Array(128)], { type: 'image/webp' }),
                        thumbDimensions: { width: 300, height: 400 },
                        viewDimensions: { width: 1200, height: 1600 },
                        mimeType: 'image/webp',
                    }),
                },
            ],
        });
        store = TestBed.inject(ProgressPhotosStore);
        crypto = TestBed.inject(PhotoCryptoService);
        backend = TestBed.inject(HttpTestingController);
    });

    afterEach(() => {
        store.revokeAllUrls();
        backend.verify();
        vi.restoreAllMocks();
    });

    it('enters no-vault state on 404 and wipes any stale device key', async () => {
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
        expect(store.galleryLoaded()).toBe(true);
        expect(keyStore.record).not.toBeNull();
    });

    it('restores directly to unlocked and loads history when device already has a valid key', async () => {
        const payload = await crypto.createVault('clave-valida');
        const serverVault = { ...payload, createdAt: '2026-12-10T10:00:00Z', updatedAt: '2026-12-10T10:00:00Z' };

        const initUnlocked = store.init(true);
        backend.expectOne(vaultUrl).flush(serverVault);
        await new Promise((r) => setTimeout(r, 10));
        backend.expectOne(firstPageUrl).flush(emptyHistory);
        await initUnlocked;
        expect(store.status()).toBe('unlocked');
        expect(store.galleryLoaded()).toBe(true);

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

        // Correct password unlocks and fetches first gallery page
        const unlockPromise = store.unlock('clave-valida');
        await new Promise((r) => setTimeout(r, 30));
        backend.expectOne(firstPageUrl).flush(emptyHistory);
        expect(await unlockPromise).toBe(true);
        expect(store.status()).toBe('unlocked');
    });

    it('rotates the vault password via PUT and resets destructively via DELETE', async () => {
        const payload: PhotoVaultPayload = await crypto.createVault('clave-actual');
        const serverVault = { ...payload, createdAt: '2026-12-10T10:00:00Z', updatedAt: '2026-12-10T10:00:00Z' };

        const initPromise = store.init(true);
        backend.expectOne(vaultUrl).flush(serverVault);
        await new Promise((r) => setTimeout(r, 10));
        backend.expectOne(firstPageUrl).flush(emptyHistory);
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

    it('processes, encrypts and uploads each pose of a check-in and reloads the gallery', async () => {
        await crypto.createVault('upload-pass');

        const frontFile = new File([new Uint8Array(16)], 'front.jpg', { type: 'image/jpeg' });
        const backFile = new File([new Uint8Array(16)], 'back.jpg', { type: 'image/jpeg' });

        const uploadPromise = store.uploadCheckIn('2026-12-08', { front: frontFile, back: backFile });

        // First pose: front
        await new Promise((r) => setTimeout(r, 20));
        const req1 = backend.expectOne(photosUrl);
        expect(req1.request.method).toBe('POST');
        expect((req1.request.body as FormData).get('pose')).toBe('front');
        req1.flush({ id: 'photo-front' });

        // Second pose: back
        await new Promise((r) => setTimeout(r, 20));
        const req2 = backend.expectOne(photosUrl);
        expect(req2.request.method).toBe('POST');
        expect((req2.request.body as FormData).get('pose')).toBe('back');
        req2.flush({ id: 'photo-back' });

        // Reload history after uploads
        await new Promise((r) => setTimeout(r, 20));
        backend.expectOne(firstPageUrl).flush({
            sessions: [
                {
                    date: '2026-12-08',
                    nearestWeight: { weight: 78.4, measuredAt: '2026-12-08T08:00:00Z', isExactDay: true },
                    photos: [
                        { id: 'photo-front', takenAt: '2026-12-08T12:00:00Z', pose: 'front', thumbSize: 93, viewSize: 157, uploadedAt: '2026-12-10T12:00:00Z' },
                        { id: 'photo-back', takenAt: '2026-12-08T12:00:00Z', pose: 'back', thumbSize: 93, viewSize: 157, uploadedAt: '2026-12-10T12:00:00Z' },
                    ],
                },
            ],
            totalSessions: 1,
            hasMore: false,
        });

        const result = await uploadPromise;
        expect(result).toEqual({ uploaded: ['front', 'back'], failed: [], errorMessage: null });
        expect(store.sessions()).toHaveLength(1);
        expect(store.sessions()[0].photos).toHaveLength(2);
    });

    it('deduplicates concurrent decrypted photo URL loads and revokes URLs on deletePhoto and revokeAllUrls', async () => {
        await crypto.createVault('decrypt-pass');
        const encrypted = await crypto.encryptBlob(new Uint8Array([0xff, 0xd8, 0xff, 0xe0, 1, 2, 3]));

        let seq = 0;
        const createSpy = vi.spyOn(URL, 'createObjectURL').mockImplementation(() => `blob:test-${++seq}`);
        const revokeSpy = vi.spyOn(URL, 'revokeObjectURL').mockImplementation(() => undefined);

        // Fire two concurrent loads for the same thumb -> only ONE HTTP request
        const p1 = store.getPhotoUrl('p-1', 'thumb');
        const p2 = store.getPhotoUrl('p-1', 'thumb');

        const req = backend.expectOne(`${photosUrl}/p-1/file?size=thumb`);
        req.flush(encrypted);

        const [url1, url2] = await Promise.all([p1, p2]);
        expect(url1).toBe('blob:test-1');
        expect(url2).toBe('blob:test-1');
        expect(createSpy).toHaveBeenCalledTimes(1);
        expect(store.peekPhotoUrl('p-1', 'thumb')).toBe('blob:test-1');

        // Delete photo revokes its cached object URL and reloads history
        const delPromise = store.deletePhoto('p-1');
        backend.expectOne(`${photosUrl}/p-1`).flush(null, { status: 204, statusText: 'No Content' });
        await new Promise((r) => setTimeout(r, 10));
        backend.expectOne(firstPageUrl).flush(emptyHistory);
        expect(await delPromise).toBe(true);

        expect(revokeSpy).toHaveBeenCalledWith('blob:test-1');
        expect(store.peekPhotoUrl('p-1', 'thumb')).toBeNull();
    });

    it('builds non-future UTC timestamps for both past dates and today', () => {
        const morningUtc = new Date('2026-12-10T08:30:00.000Z');
        expect(buildTakenAtUtc('2026-12-01', morningUtc)).toBe('2026-12-01T12:00:00.000Z');
        expect(buildTakenAtUtc('2026-12-10', morningUtc)).toBe('2026-12-10T08:30:00.000Z');
    });
});
