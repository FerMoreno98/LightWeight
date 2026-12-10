import { InjectionToken } from '@angular/core';

/** Record persisted locally in IndexedDB: non-extractable AES-GCM CryptoKey + sliding inactivity timestamp */
export interface StoredPhotoKeyRecord {
    key: CryptoKey;
    /** Unix epoch milliseconds of the last time the key was unlocked or used */
    lastUsedAt: number;
}

/** Storage port for persisting the unlocked photo key on the current device */
export interface PhotoKeyStore {
    load(): Promise<StoredPhotoKeyRecord | null>;
    save(record: StoredPhotoKeyRecord): Promise<void>;
    clear(): Promise<void>;
}

const DB_NAME = 'lightweight-photo-vault';
const DB_VERSION = 1;
const STORE_NAME = 'keys';
const RECORD_KEY = 'dek';

/**
 * Browser IndexedDB implementation storing the non-extractable WebCrypto CryptoKey directly via structured clone.
 * JavaScript can invoke encrypt/decrypt with the stored handle without ever being able to export raw key bytes.
 */
export class IndexedDbPhotoKeyStore implements PhotoKeyStore {
    async load(): Promise<StoredPhotoKeyRecord | null> {
        if (typeof indexedDB === 'undefined') {
            return null;
        }

        const db = await this.openDb();
        try {
            return await new Promise<StoredPhotoKeyRecord | null>((resolve, reject) => {
                const tx = db.transaction(STORE_NAME, 'readonly');
                const request = tx.objectStore(STORE_NAME).get(RECORD_KEY);
                request.onsuccess = () => {
                    const value = request.result as StoredPhotoKeyRecord | undefined;
                    if (!value || !value.key || typeof value.lastUsedAt !== 'number') {
                        resolve(null);
                        return;
                    }
                    resolve(value);
                };
                request.onerror = () => reject(request.error ?? new Error('Failed to read photo key from IndexedDB'));
            });
        } finally {
            db.close();
        }
    }

    async save(record: StoredPhotoKeyRecord): Promise<void> {
        if (typeof indexedDB === 'undefined') {
            return;
        }

        const db = await this.openDb();
        try {
            await new Promise<void>((resolve, reject) => {
                const tx = db.transaction(STORE_NAME, 'readwrite');
                tx.objectStore(STORE_NAME).put(record, RECORD_KEY);
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error ?? new Error('Failed to persist photo key in IndexedDB'));
                tx.onabort = () => reject(tx.error ?? new Error('IndexedDB transaction aborted'));
            });
        } finally {
            db.close();
        }
    }

    async clear(): Promise<void> {
        if (typeof indexedDB === 'undefined') {
            return;
        }

        const db = await this.openDb();
        try {
            await new Promise<void>((resolve, reject) => {
                const tx = db.transaction(STORE_NAME, 'readwrite');
                tx.objectStore(STORE_NAME).delete(RECORD_KEY);
                tx.oncomplete = () => resolve();
                tx.onerror = () => reject(tx.error ?? new Error('Failed to delete photo key from IndexedDB'));
                tx.onabort = () => reject(tx.error ?? new Error('IndexedDB transaction aborted'));
            });
        } finally {
            db.close();
        }
    }

    private openDb(): Promise<IDBDatabase> {
        return new Promise<IDBDatabase>((resolve, reject) => {
            const request = indexedDB.open(DB_NAME, DB_VERSION);
            request.onupgradeneeded = () => {
                const db = request.result;
                if (!db.objectStoreNames.contains(STORE_NAME)) {
                    db.createObjectStore(STORE_NAME);
                }
            };
            request.onsuccess = () => resolve(request.result);
            request.onerror = () => reject(request.error ?? new Error('Failed to open photo vault IndexedDB'));
        });
    }
}

export const PHOTO_KEY_STORE = new InjectionToken<PhotoKeyStore>('PHOTO_KEY_STORE', {
    providedIn: 'root',
    factory: () => new IndexedDbPhotoKeyStore(),
});
