import { Injector } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { SESSION_CLEANUP_HOOKS, TokenStorageService } from '../../../Core/Auth/token-storage.service';
import {
    AES_GCM_IV_BYTES,
    base64ToBytes,
    bytesToBase64,
    detectImageMimeType,
    PHOTO_BLOB_VERSION,
    PHOTO_CRYPTO_CLOCK,
    PHOTO_CRYPTO_ITERATIONS,
    PHOTO_KEY_INACTIVITY_MS,
    PHOTO_PBKDF2_ITERATIONS,
    PHOTO_SALT_BYTES,
    PhotoCryptoService,
    PhotoVaultLockedError,
    UnsupportedPhotoFormatError,
    WrongPhotoPasswordError,
} from './photo-crypto.service';
import { PHOTO_KEY_STORE, PhotoKeyStore, StoredPhotoKeyRecord } from './photo-key-storage';

class InMemoryPhotoKeyStore implements PhotoKeyStore {
    record: StoredPhotoKeyRecord | null = null;
    saveCount = 0;
    clearCount = 0;

    async load(): Promise<StoredPhotoKeyRecord | null> {
        return this.record;
    }

    async save(record: StoredPhotoKeyRecord): Promise<void> {
        this.record = record;
        this.saveCount++;
    }

    async clear(): Promise<void> {
        this.record = null;
        this.clearCount++;
    }
}

/** Minimal valid WebP header + dummy payload bytes for MIME auto-detection tests */
function sampleWebpBytes(): Uint8Array {
    return new Uint8Array([
        0x52, 0x49, 0x46, 0x46, // RIFF
        0x10, 0x00, 0x00, 0x00,
        0x57, 0x45, 0x42, 0x50, // WEBP
        0x56, 0x50, 0x38, 0x20,
        0xde, 0xad, 0xbe, 0xef,
    ]);
}

function sampleJpegBytes(): Uint8Array {
    return new Uint8Array([0xff, 0xd8, 0xff, 0xe0, 0x00, 0x10, 0x4a, 0x46, 0x49, 0x46]);
}

describe('PhotoCryptoService', () => {
    let store: InMemoryPhotoKeyStore;
    let currentTime: number;
    let service: PhotoCryptoService;

    const setup = (iterations = 1_000, existingStore?: InMemoryPhotoKeyStore) => {
        TestBed.resetTestingModule();
        store = existingStore ?? new InMemoryPhotoKeyStore();
        currentTime = Date.UTC(2026, 11, 10, 12, 0, 0);

        TestBed.configureTestingModule({
            providers: [
                { provide: PHOTO_KEY_STORE, useValue: store },
                { provide: PHOTO_CRYPTO_CLOCK, useValue: () => currentTime },
                { provide: PHOTO_CRYPTO_ITERATIONS, useValue: iterations },
                {
                    provide: SESSION_CLEANUP_HOOKS,
                    multi: true,
                    useFactory: () => {
                        const injector = TestBed.inject(Injector);
                        return () => injector.get(PhotoCryptoService).clearLocalKey();
                    },
                },
            ],
        });

        service = TestBed.inject(PhotoCryptoService);
    };

    beforeEach(() => setup());

    it('creates a vault with 16-byte salt, 60-byte wrappedKey and stores a non-extractable key', async () => {
        const vault = await service.createVault('mi-clave-secreta');

        expect(base64ToBytes(vault.salt).byteLength).toBe(PHOTO_SALT_BYTES);
        expect(base64ToBytes(vault.wrappedKey).byteLength).toBe(60); // 12 IV + 32 DEK + 16 GCM tag
        expect(vault.iterations).toBe(1_000);
        expect(service.isUnlocked()).toBe(true);
        expect(store.record).not.toBeNull();
        expect(store.record!.key.extractable).toBe(false);
        expect(store.record!.lastUsedAt).toBe(currentTime);
    });

    it('uses 600,000 PBKDF2 iterations by default in production configuration', async () => {
        TestBed.resetTestingModule();
        const defaultStore = new InMemoryPhotoKeyStore();
        TestBed.configureTestingModule({
            providers: [{ provide: PHOTO_KEY_STORE, useValue: defaultStore }],
        });
        const prodService = TestBed.inject(PhotoCryptoService);

        const vault = await prodService.createVault('prod-password-123');

        expect(vault.iterations).toBe(PHOTO_PBKDF2_ITERATIONS);
        expect(defaultStore.record?.key.extractable).toBe(false);
    });

    it('encrypts and decrypts a blob round-trip with versioned header, unique IVs and MIME detection', async () => {
        await service.createVault('secret-pass');
        const original = sampleWebpBytes();

        const enc1 = await service.encryptBlob(original);
        const enc2 = await service.encryptBlob(original);

        const enc1Bytes = new Uint8Array(await enc1.arrayBuffer());
        const enc2Bytes = new Uint8Array(await enc2.arrayBuffer());

        expect(enc1.type).toBe('application/octet-stream');
        expect(enc1Bytes[0]).toBe(PHOTO_BLOB_VERSION);
        expect(enc1Bytes.byteLength).toBe(1 + AES_GCM_IV_BYTES + original.byteLength + 16);
        // Fresh random IV per encryption ensures identical plaintexts produce different ciphertexts
        expect(bytesToBase64(enc1Bytes.subarray(1, 13))).not.toBe(bytesToBase64(enc2Bytes.subarray(1, 13)));

        const decrypted = await service.decryptBlob(enc1);
        expect(decrypted.type).toBe('image/webp');
        expect(new Uint8Array(await decrypted.arrayBuffer())).toEqual(original);
    });

    it('unlocks on a second device with the server vault and decrypts photos uploaded from the first', async () => {
        const vault = await service.createVault('contraseña-fotos');
        const original = sampleJpegBytes();
        const encrypted = await service.encryptBlob(original);

        // Simulate a fresh browser/device with an empty IndexedDB store
        setup(1_000, new InMemoryPhotoKeyStore());
        expect(service.isUnlocked()).toBe(false);

        await service.unlockVault(vault, 'contraseña-fotos');
        expect(service.isUnlocked()).toBe(true);
        expect(store.record?.key.extractable).toBe(false);

        const decrypted = await service.decryptBlob(encrypted);
        expect(decrypted.type).toBe('image/jpeg');
        expect(new Uint8Array(await decrypted.arrayBuffer())).toEqual(original);
    });

    it('rejects a wrong password with WrongPhotoPasswordError and keeps the vault locked', async () => {
        const vault = await service.createVault('correcta');

        setup(1_000, new InMemoryPhotoKeyStore());

        await expect(service.unlockVault(vault, 'incorrecta')).rejects.toBeInstanceOf(WrongPhotoPasswordError);
        expect(service.isUnlocked()).toBe(false);
        expect(store.record).toBeNull();
    });

    it('changes the vault password without needing to re-encrypt existing photos', async () => {
        const vaultV1 = await service.createVault('clave-vieja');
        const original = sampleWebpBytes();
        const encryptedBeforeChange = await service.encryptBlob(original);

        const vaultV2 = await service.changePassword(vaultV1, 'clave-vieja', 'clave-nueva');
        expect(vaultV2.salt).not.toBe(vaultV1.salt);
        expect(vaultV2.wrappedKey).not.toBe(vaultV1.wrappedKey);

        // Simulate a new device unlocking with the updated server vault
        setup(1_000, new InMemoryPhotoKeyStore());
        await expect(service.unlockVault(vaultV2, 'clave-vieja')).rejects.toBeInstanceOf(WrongPhotoPasswordError);

        await service.unlockVault(vaultV2, 'clave-nueva');
        const decrypted = await service.decryptBlob(encryptedBeforeChange);
        expect(new Uint8Array(await decrypted.arrayBuffer())).toEqual(original);
    });

    it('restores the persisted key within 30 days and expires it after 30 days of inactivity', async () => {
        await service.createVault('clave-persistida');
        const sharedStore = store;

        // 29 days later on a fresh tab: should restore without asking for the password
        setup(1_000, sharedStore);
        currentTime = Date.UTC(2026, 11, 10, 12, 0, 0) + PHOTO_KEY_INACTIVITY_MS - 60_000;
        expect(await service.tryRestoreFromDevice()).toBe(true);
        expect(service.isUnlocked()).toBe(true);
        expect(sharedStore.record?.lastUsedAt).toBe(currentTime);

        // 30 days + 1 ms after last use on another tab: must expire and purge the key
        setup(1_000, sharedStore);
        currentTime = sharedStore.record!.lastUsedAt + PHOTO_KEY_INACTIVITY_MS + 1;
        expect(await service.tryRestoreFromDevice()).toBe(false);
        expect(service.isUnlocked()).toBe(false);
        expect(sharedStore.record).toBeNull();
    });

    it('rejects tampered ciphertext, unsupported version headers, truncated payloads and locked calls', async () => {
        await expect(service.encryptBlob(sampleWebpBytes())).rejects.toBeInstanceOf(PhotoVaultLockedError);
        await expect(service.decryptBlob(new Uint8Array(40))).rejects.toBeInstanceOf(PhotoVaultLockedError);

        await service.createVault('secret');
        const encrypted = await service.encryptBlob(sampleWebpBytes());
        const bytes = new Uint8Array(await encrypted.arrayBuffer());

        // Tamper a ciphertext byte -> GCM tag must fail
        const tampered = bytes.slice();
        tampered[tampered.length - 1] ^= 0xff;
        await expect(service.decryptBlob(tampered)).rejects.toBeInstanceOf(UnsupportedPhotoFormatError);

        // Wrong version byte
        const wrongVersion = bytes.slice();
        wrongVersion[0] = 99;
        await expect(service.decryptBlob(wrongVersion)).rejects.toBeInstanceOf(UnsupportedPhotoFormatError);

        // Truncated below 29 bytes
        await expect(service.decryptBlob(new Uint8Array(10))).rejects.toBeInstanceOf(UnsupportedPhotoFormatError);
    });

    it('clears both RAM and persisted key when TokenStorageService.clear() runs on logout', async () => {
        await service.createVault('logout-test');
        expect(service.isUnlocked()).toBe(true);
        expect(store.record).not.toBeNull();

        const tokenStorage = TestBed.inject(TokenStorageService);
        tokenStorage.setAccessToken('jwt-token');
        tokenStorage.clear();

        // Allow the async cleanup hook to settle
        await new Promise((resolve) => setTimeout(resolve));

        expect(tokenStorage.getAccessToken()).toBeNull();
        expect(service.isUnlocked()).toBe(false);
        expect(store.record).toBeNull();
        expect(store.clearCount).toBeGreaterThanOrEqual(1);
    });

    it('detects WebP, JPEG, PNG and falls back to application/octet-stream', () => {
        expect(detectImageMimeType(sampleWebpBytes())).toBe('image/webp');
        expect(detectImageMimeType(sampleJpegBytes())).toBe('image/jpeg');
        expect(detectImageMimeType(new Uint8Array([0x89, 0x50, 0x4e, 0x47, 0x0d, 0x0a, 0x1a, 0x0a]))).toBe('image/png');
        expect(detectImageMimeType(new Uint8Array([1, 2, 3, 4]))).toBe('application/octet-stream');
    });
});
