import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
    PhotoCryptoService,
    WrongPhotoPasswordError,
} from '../data/photo-crypto.service';
import {
    PhotoVaultDto,
    ProgressPhotosApiService,
} from '../data/progress-photos-api.service';

export type PhotoVaultStatus = 'loading' | 'no-vault' | 'locked' | 'unlocked' | 'error';

/**
 * Manages the E2E encrypted photo vault lifecycle on the client:
 * loading vault state, restoring the device key from IndexedDB, creating, unlocking,
 * rotating the password and destructively resetting the vault.
 */
@Injectable({ providedIn: 'root' })
export class ProgressPhotosStore {
    private api = inject(ProgressPhotosApiService);
    private crypto = inject(PhotoCryptoService);

    private _initialized = signal(false);
    private _loadError = signal(false);
    private _vault = signal<PhotoVaultDto | null>(null);
    private _busy = signal(false);
    private _error = signal<string | null>(null);

    readonly vault = this._vault.asReadonly();
    readonly busy = this._busy.asReadonly();
    readonly error = this._error.asReadonly();

    /**
     * Reactive vault state. Reads crypto.isUnlocked() so clearing the key on logout
     * immediately reflects as 'locked' even if the component stays mounted.
     */
    readonly status = computed<PhotoVaultStatus>(() => {
        if (!this._initialized()) {
            return 'loading';
        }
        if (this._loadError()) {
            return 'error';
        }
        if (!this._vault()) {
            return 'no-vault';
        }
        return this.crypto.isUnlocked() ? 'unlocked' : 'locked';
    });

    /** Loads vault metadata from the API and attempts to restore the device key from IndexedDB */
    async init(forceReload = false): Promise<void> {
        if (this._initialized() && !this._loadError() && !forceReload && this.crypto.isUnlocked()) {
            return;
        }

        this._initialized.set(false);
        this._loadError.set(false);
        this._error.set(null);

        try {
            const vault = await firstValueFrom(this.api.getVault());
            this._vault.set(vault);

            if (!vault) {
                // Ensure no stale local key remains if the vault was reset from another device
                await this.crypto.clearLocalKey();
            } else {
                await this.crypto.tryRestoreFromDevice();
            }
        } catch {
            this._loadError.set(true);
            this._error.set('No se ha podido comprobar el estado de tu caja de fotos');
        } finally {
            this._initialized.set(true);
        }
    }

    /** Creates the user's photo vault on the server and unlocks this device */
    async createVault(password: string): Promise<boolean> {
        this._busy.set(true);
        this._error.set(null);

        try {
            const payload = await this.crypto.createVault(password);
            try {
                await firstValueFrom(this.api.createVault(payload));
            } catch (apiError) {
                // Roll back local key if server persistence failed
                await this.crypto.clearLocalKey();
                throw apiError;
            }

            const nowIso = new Date().toISOString();
            this._vault.set({ ...payload, createdAt: nowIso, updatedAt: nowIso });
            return true;
        } catch {
            this._error.set('No se ha podido crear la caja de fotos. Vuelve a intentarlo');
            return false;
        } finally {
            this._busy.set(false);
        }
    }

    /** Unlocks the vault on this device using the user's photo password */
    async unlock(password: string): Promise<boolean> {
        const currentVault = this._vault();
        if (!currentVault) {
            return false;
        }

        this._busy.set(true);
        this._error.set(null);

        try {
            await this.crypto.unlockVault(currentVault, password);
            return true;
        } catch (error) {
            if (error instanceof WrongPhotoPasswordError) {
                this._error.set('Contraseña incorrecta. Vuelve a intentarlo');
            } else {
                this._error.set('No se ha podido desbloquear la caja de fotos');
            }
            return false;
        } finally {
            this._busy.set(false);
        }
    }

    /** Re-wraps the same photo key with a new password and updates the vault on the server */
    async changePassword(currentPassword: string, newPassword: string): Promise<boolean> {
        const currentVault = this._vault();
        if (!currentVault) {
            return false;
        }

        this._busy.set(true);
        this._error.set(null);

        try {
            const updatedPayload = await this.crypto.changePassword(currentVault, currentPassword, newPassword);
            await firstValueFrom(this.api.changeVaultPassword(updatedPayload));

            this._vault.set({
                ...currentVault,
                ...updatedPayload,
                updatedAt: new Date().toISOString(),
            });
            return true;
        } catch (error) {
            if (error instanceof WrongPhotoPasswordError) {
                this._error.set('La contraseña actual no es correcta');
            } else {
                this._error.set('No se ha podido cambiar la contraseña. Vuelve a intentarlo');
            }
            return false;
        } finally {
            this._busy.set(false);
        }
    }

    /** Permanently deletes all photos and the vault on the server, then clears the local device key */
    async resetVault(): Promise<boolean> {
        this._busy.set(true);
        this._error.set(null);

        try {
            await firstValueFrom(this.api.resetVault());
            await this.crypto.clearLocalKey();
            this._vault.set(null);
            return true;
        } catch {
            this._error.set('No se han podido borrar tus fotos. Vuelve a intentarlo');
            return false;
        } finally {
            this._busy.set(false);
        }
    }

    clearError(): void {
        this._error.set(null);
    }
}
