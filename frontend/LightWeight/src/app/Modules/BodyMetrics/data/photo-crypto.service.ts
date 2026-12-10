import { inject, InjectionToken, Service, signal } from '@angular/core';
import { PHOTO_KEY_STORE } from './photo-key-storage';

/** Envelope format version written as the first byte of every encrypted photo blob */
export const PHOTO_BLOB_VERSION = 1;
/** AES-GCM nonce length, in bytes (unique random IV per blob and per wrapped key) */
export const AES_GCM_IV_BYTES = 12;
/** AES-GCM authentication tag length, in bytes */
export const AES_GCM_TAG_BYTES = 16;
/** Minimum valid encrypted photo payload: [1-byte version][12-byte IV][16-byte GCM tag] */
export const MIN_ENCRYPTED_BLOB_BYTES = 1 + AES_GCM_IV_BYTES + AES_GCM_TAG_BYTES;
/** PBKDF2 random salt length, in bytes (must match backend PhotoVault.SaltLengthBytes) */
export const PHOTO_SALT_BYTES = 16;
/** Default PBKDF2-SHA256 iterations (OWASP 2023+ recommendation; backend accepts 100k..2M) */
export const PHOTO_PBKDF2_ITERATIONS = 600_000;
/** Persisted device keys expire after 30 days without use */
export const PHOTO_KEY_INACTIVITY_MS = 30 * 24 * 60 * 60 * 1000;

/** Vault metadata exchanged with the backend API (salt and wrappedKey encoded as Base64) */
export interface PhotoVaultPayload {
    salt: string;
    iterations: number;
    wrappedKey: string;
}

/** Thrown when the user's photo password fails AES-GCM unwrapping of the vault key */
export class WrongPhotoPasswordError extends Error {
    constructor() {
        super('Contraseña de fotos incorrecta');
        this.name = 'WrongPhotoPasswordError';
    }
}

/** Thrown when attempting to encrypt or decrypt before unlocking the photo vault */
export class PhotoVaultLockedError extends Error {
    constructor() {
        super('La caja de fotos está bloqueada');
        this.name = 'PhotoVaultLockedError';
    }
}

/** Thrown when an encrypted blob has an unknown version header or is truncated/corrupt */
export class UnsupportedPhotoFormatError extends Error {
    constructor(message = 'Formato de foto cifrada no soportado o dañado') {
        super(message);
        this.name = 'UnsupportedPhotoFormatError';
    }
}

/** Clock token so unit tests can simulate the 30-day inactivity expiration deterministically */
export const PHOTO_CRYPTO_CLOCK = new InjectionToken<() => number>('PHOTO_CRYPTO_CLOCK', {
    providedIn: 'root',
    factory: () => () => Date.now(),
});

/** PBKDF2 iteration count token (defaults to 600,000; tests can override for speed) */
export const PHOTO_CRYPTO_ITERATIONS = new InjectionToken<number>('PHOTO_CRYPTO_ITERATIONS', {
    providedIn: 'root',
    factory: () => PHOTO_PBKDF2_ITERATIONS,
});

/**
 * Client-side zero-knowledge envelope encryption for progress photos using native WebCrypto:
 * - A random 256-bit AES-GCM data-encryption key (DEK) encrypts all photos of the user.
 * - A PBKDF2-SHA256 key-encryption key (KEK) derived from the photo password wraps the DEK.
 * - Once unlocked on a device, the DEK is kept in IndexedDB as a non-extractable CryptoKey
 *   for up to 30 days of inactivity and wiped automatically on logout.
 */
@Service()
export class PhotoCryptoService {
    private keyStore = inject(PHOTO_KEY_STORE);
    private now = inject(PHOTO_CRYPTO_CLOCK);
    private defaultIterations = inject(PHOTO_CRYPTO_ITERATIONS);

    private activeKey: CryptoKey | null = null;
    private lastTouchedAt = 0;
    private _isUnlocked = signal(false);

    /** Whether the photo DEK is currently loaded in memory and ready to encrypt/decrypt */
    readonly isUnlocked = this._isUnlocked.asReadonly();

    /**
     * Generates a brand-new random photo key, wraps it with the chosen password and stores a
     * non-extractable copy on this device. Returns the Base64 vault payload to send to POST /photos/vault.
     */
    async createVault(password: string): Promise<PhotoVaultPayload> {
        this.ensureNonEmptyPassword(password);

        const subtle = this.getSubtle();
        const salt = this.randomBytes(PHOTO_SALT_BYTES);
        const iterations = this.defaultIterations;

        // Generate temporarily extractable so wrapKey can export & encrypt it into wrappedKey
        const extractableDek = await subtle.generateKey(
            { name: 'AES-GCM', length: 256 },
            true,
            ['encrypt', 'decrypt']
        );

        const kek = await this.deriveKek(password, salt, iterations);
        const wrappedKey = await this.wrapDek(extractableDek, kek);

        // Immediately re-unwrap as non-extractable before keeping it in memory or IndexedDB
        const nonExtractableDek = await this.unwrapDek(wrappedKey, kek, false);
        await this.activateKey(nonExtractableDek);

        return {
            salt: bytesToBase64(salt),
            iterations,
            wrappedKey: bytesToBase64(wrappedKey),
        };
    }

    /**
     * Unlocks an existing vault using the user's photo password, unwrapping the DEK as non-extractable
     * and saving it in IndexedDB with the current timestamp.
     * Throws WrongPhotoPasswordError if the password does not match.
     */
    async unlockVault(vault: PhotoVaultPayload, password: string): Promise<void> {
        this.ensureNonEmptyPassword(password);

        const salt = base64ToBytes(vault.salt);
        const wrappedKey = base64ToBytes(vault.wrappedKey);
        const kek = await this.deriveKek(password, salt, vault.iterations);
        const nonExtractableDek = await this.unwrapDek(wrappedKey, kek, false);

        await this.activateKey(nonExtractableDek);
    }

    /**
     * Rotates the photo password without re-encrypting any stored photos:
     * unwraps the existing DEK using the current password, wraps the exact same DEK with a fresh salt
     * and the new password, and returns the payload for PUT /photos/vault.
     */
    async changePassword(
        currentVault: PhotoVaultPayload,
        currentPassword: string,
        newPassword: string
    ): Promise<PhotoVaultPayload> {
        this.ensureNonEmptyPassword(currentPassword);
        this.ensureNonEmptyPassword(newPassword);

        const oldSalt = base64ToBytes(currentVault.salt);
        const oldWrappedKey = base64ToBytes(currentVault.wrappedKey);
        const oldKek = await this.deriveKek(currentPassword, oldSalt, currentVault.iterations);

        // Unwrap as extractable only for the duration of re-wrapping with the new KEK
        const extractableDek = await this.unwrapDek(oldWrappedKey, oldKek, true);

        const newSalt = this.randomBytes(PHOTO_SALT_BYTES);
        const iterations = this.defaultIterations;
        const newKek = await this.deriveKek(newPassword, newSalt, iterations);
        const newWrappedKey = await this.wrapDek(extractableDek, newKek);

        const nonExtractableDek = await this.unwrapDek(newWrappedKey, newKek, false);
        await this.activateKey(nonExtractableDek);

        return {
            salt: bytesToBase64(newSalt),
            iterations,
            wrappedKey: bytesToBase64(newWrappedKey),
        };
    }

    /**
     * Attempts to restore a previously unlocked non-extractable DEK from IndexedDB.
     * If the key has not been used in over 30 days, it is wiped and false is returned.
     */
    async tryRestoreFromDevice(): Promise<boolean> {
        if (this.activeKey) {
            return true;
        }

        const record = await this.keyStore.load();
        if (!record) {
            return false;
        }

        const currentTime = this.now();
        if (currentTime - record.lastUsedAt > PHOTO_KEY_INACTIVITY_MS) {
            await this.clearLocalKey();
            return false;
        }

        await this.activateKey(record.key);
        return true;
    }

    /** Clears the in-memory DEK and removes the persisted key from IndexedDB (called on logout or vault reset) */
    async clearLocalKey(): Promise<void> {
        this.activeKey = null;
        this.lastTouchedAt = 0;
        this._isUnlocked.set(false);
        await this.keyStore.clear();
    }

    /**
     * Encrypts a binary image payload into the versioned envelope:
     * [version: 1 byte][IV: 12 bytes][AES-256-GCM ciphertext + 16-byte tag].
     */
    async encryptBlob(plain: Blob | ArrayBuffer | Uint8Array): Promise<Blob> {
        const key = this.requireActiveKey();
        const plainBytes = await toUint8Array(plain);
        const iv = this.randomBytes(AES_GCM_IV_BYTES);

        const ciphertextBuffer = await this.getSubtle().encrypt(
            { name: 'AES-GCM', iv },
            key,
            toBufferCopy(plainBytes)
        );
        const ciphertext = new Uint8Array(ciphertextBuffer);

        const envelope = new Uint8Array(1 + AES_GCM_IV_BYTES + ciphertext.byteLength);
        envelope[0] = PHOTO_BLOB_VERSION;
        envelope.set(iv, 1);
        envelope.set(ciphertext, 1 + AES_GCM_IV_BYTES);

        await this.touchLastUsedIfNeeded();
        return new Blob([envelope], { type: 'application/octet-stream' });
    }

    /**
     * Decrypts a versioned encrypted photo blob and returns an image Blob with its detected MIME type
     * (WebP, JPEG or PNG) so URL.createObjectURL works directly in <img> tags.
     */
    async decryptBlob(encrypted: Blob | ArrayBuffer | Uint8Array, mimeType?: string): Promise<Blob> {
        const key = this.requireActiveKey();
        const bytes = await toUint8Array(encrypted);

        if (bytes.byteLength < MIN_ENCRYPTED_BLOB_BYTES) {
            throw new UnsupportedPhotoFormatError('El archivo cifrado está incompleto');
        }

        const version = bytes[0];
        if (version !== PHOTO_BLOB_VERSION) {
            throw new UnsupportedPhotoFormatError(`Versión de cifrado no soportada: ${version}`);
        }

        const iv = bytes.slice(1, 1 + AES_GCM_IV_BYTES);
        const ciphertext = bytes.slice(1 + AES_GCM_IV_BYTES);

        let plainBuffer: ArrayBuffer;
        try {
            plainBuffer = await this.getSubtle().decrypt({ name: 'AES-GCM', iv }, key, ciphertext);
        } catch {
            throw new UnsupportedPhotoFormatError('No se pudo descifrar la imagen');
        }

        await this.touchLastUsedIfNeeded();
        const plainBytes = new Uint8Array(plainBuffer);
        const resolvedMime = mimeType ?? detectImageMimeType(plainBytes);
        return new Blob([plainBytes], { type: resolvedMime });
    }

    private requireActiveKey(): CryptoKey {
        if (!this.activeKey) {
            throw new PhotoVaultLockedError();
        }
        return this.activeKey;
    }

    private ensureNonEmptyPassword(password: string): void {
        if (!password || password.length === 0) {
            throw new WrongPhotoPasswordError();
        }
    }

    private async activateKey(key: CryptoKey): Promise<void> {
        const timestamp = this.now();
        this.activeKey = key;
        this.lastTouchedAt = timestamp;
        this._isUnlocked.set(true);
        await this.keyStore.save({ key, lastUsedAt: timestamp });
    }

    /** Avoid rewriting IndexedDB on every single thumbnail in a gallery batch (refresh at most once per minute) */
    private async touchLastUsedIfNeeded(): Promise<void> {
        if (!this.activeKey) {
            return;
        }
        const currentTime = this.now();
        if (currentTime - this.lastTouchedAt < 60_000) {
            return;
        }
        this.lastTouchedAt = currentTime;
        await this.keyStore.save({ key: this.activeKey, lastUsedAt: currentTime });
    }

    private async deriveKek(password: string, salt: Uint8Array, iterations: number): Promise<CryptoKey> {
        const subtle = this.getSubtle();
        const passwordBytes = new TextEncoder().encode(password);
        const baseKey = await subtle.importKey('raw', toBufferCopy(passwordBytes), 'PBKDF2', false, ['deriveKey']);

        return subtle.deriveKey(
            {
                name: 'PBKDF2',
                salt: toBufferCopy(salt),
                iterations,
                hash: 'SHA-256',
            },
            baseKey,
            { name: 'AES-GCM', length: 256 },
            false,
            ['wrapKey', 'unwrapKey']
        );
    }

    private async wrapDek(dek: CryptoKey, kek: CryptoKey): Promise<Uint8Array<ArrayBuffer>> {
        const iv = this.randomBytes(AES_GCM_IV_BYTES);
        const wrappedBuffer = await this.getSubtle().wrapKey('raw', dek, kek, { name: 'AES-GCM', iv });
        const wrappedBytes = new Uint8Array(wrappedBuffer);

        // Layout: [12-byte IV][AES-GCM ciphertext of 32-byte raw key + 16-byte tag] = 60 bytes
        const output = new Uint8Array(AES_GCM_IV_BYTES + wrappedBytes.byteLength);
        output.set(iv, 0);
        output.set(wrappedBytes, AES_GCM_IV_BYTES);
        return output;
    }

    private async unwrapDek(wrappedKey: Uint8Array, kek: CryptoKey, extractable: boolean): Promise<CryptoKey> {
        if (wrappedKey.byteLength < AES_GCM_IV_BYTES + AES_GCM_TAG_BYTES + 1) {
            throw new UnsupportedPhotoFormatError('La clave envuelta del servidor es inválida');
        }

        const iv = wrappedKey.slice(0, AES_GCM_IV_BYTES);
        const ciphertext = wrappedKey.slice(AES_GCM_IV_BYTES);

        try {
            return await this.getSubtle().unwrapKey(
                'raw',
                ciphertext,
                kek,
                { name: 'AES-GCM', iv },
                { name: 'AES-GCM', length: 256 },
                extractable,
                ['encrypt', 'decrypt']
            );
        } catch {
            // AES-GCM authentication tag verification fails whenever the derived KEK (password) is wrong
            throw new WrongPhotoPasswordError();
        }
    }

    private getSubtle(): SubtleCrypto {
        if (typeof globalThis.crypto?.subtle === 'undefined') {
            throw new Error('WebCrypto API no está disponible en este navegador o contexto inseguro');
        }
        return globalThis.crypto.subtle;
    }

    private randomBytes(length: number): Uint8Array<ArrayBuffer> {
        const bytes = new Uint8Array(length);
        globalThis.crypto.getRandomValues(bytes);
        return bytes;
    }
}

/** Encodes binary bytes into standard Base64 (compatible with .NET System.Text.Json byte[]) */
export function bytesToBase64(bytes: Uint8Array): string {
    let binary = '';
    const chunkSize = 0x8000;
    for (let i = 0; i < bytes.length; i += chunkSize) {
        const slice = bytes.subarray(i, i + chunkSize);
        binary += String.fromCharCode(...slice);
    }
    return btoa(binary);
}

/** Decodes standard Base64 into binary bytes */
export function base64ToBytes(base64: string): Uint8Array<ArrayBuffer> {
    const binary = atob(base64);
    const bytes = new Uint8Array(binary.length);
    for (let i = 0; i < binary.length; i++) {
        bytes[i] = binary.charCodeAt(i);
    }
    return bytes;
}

/** Inspects magic bytes of a decrypted image so object URLs get the proper Content-Type */
export function detectImageMimeType(bytes: Uint8Array): string {
    // WebP: "RIFF" + 4 bytes size + "WEBP"
    if (
        bytes.length >= 12 &&
        bytes[0] === 0x52 && bytes[1] === 0x49 && bytes[2] === 0x46 && bytes[3] === 0x46 &&
        bytes[8] === 0x57 && bytes[9] === 0x45 && bytes[10] === 0x42 && bytes[11] === 0x50
    ) {
        return 'image/webp';
    }
    // JPEG: FF D8 FF
    if (bytes.length >= 3 && bytes[0] === 0xff && bytes[1] === 0xd8 && bytes[2] === 0xff) {
        return 'image/jpeg';
    }
    // PNG: 89 50 4E 47 0D 0A 1A 0A
    if (
        bytes.length >= 8 &&
        bytes[0] === 0x89 && bytes[1] === 0x50 && bytes[2] === 0x4e && bytes[3] === 0x47 &&
        bytes[4] === 0x0d && bytes[5] === 0x0a && bytes[6] === 0x1a && bytes[7] === 0x0a
    ) {
        return 'image/png';
    }
    return 'application/octet-stream';
}

async function toUint8Array(input: Blob | ArrayBuffer | Uint8Array): Promise<Uint8Array<ArrayBuffer>> {
    if (input instanceof Uint8Array) {
        return toBufferCopy(input);
    }
    if (input instanceof ArrayBuffer) {
        return new Uint8Array(input.slice(0));
    }
    return new Uint8Array(await input.arrayBuffer());
}

/** Copies into a tightly-scoped Uint8Array<ArrayBuffer> to satisfy strict TS6 BufferSource typing */
function toBufferCopy(bytes: Uint8Array): Uint8Array<ArrayBuffer> {
    const copy = new Uint8Array(bytes.byteLength);
    copy.set(bytes);
    return copy;
}
