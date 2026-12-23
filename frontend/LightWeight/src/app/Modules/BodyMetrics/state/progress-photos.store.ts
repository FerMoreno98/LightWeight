import { HttpErrorResponse } from '@angular/common/http';
import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
    PhotoCryptoService,
    WrongPhotoPasswordError,
} from '../data/photo-crypto.service';
import {
    PHOTO_PROCESSOR,
    PhotoProcessingError,
} from '../data/photo-processing';
import {
    PhotoCheckInDto,
    PhotoFileVariant,
    PhotoPose,
    PhotoVaultDto,
    ProgressPhotosApiService,
} from '../data/progress-photos-api.service';
import { DashboardApiService, EvolutionPoint } from '../../Dashboard/data/dashboard-api.service';
import { BodyMetricsChartsStore } from '../../Dashboard/state/body-metrics-charts.store';
import { buildTakenAtUtc, PHOTO_POSES } from '../UI/photos-panel/photo-utils';

export type PhotoVaultStatus = 'loading' | 'no-vault' | 'locked' | 'unlocked' | 'error';

export interface UploadCheckInResult {
    uploaded: PhotoPose[];
    failed: PhotoPose[];
    errorMessage: string | null;
}

const HISTORY_PAGE_SIZE = 10;

/**
 * Manages the E2E encrypted photo vault lifecycle, paginated check-in gallery,
 * upload pipeline (canvas resize -> WebCrypto encrypt -> multipart upload)
 * and memory-safe object URL cache for decrypted thumbnails and full views.
 */
@Injectable({ providedIn: 'root' })
export class ProgressPhotosStore {
    private api = inject(ProgressPhotosApiService);
    private crypto = inject(PhotoCryptoService);
    private processPhoto = inject(PHOTO_PROCESSOR);
    private dashboardApi = inject(DashboardApiService);
    private chartsStore = inject(BodyMetricsChartsStore);

    private _initialized = signal(false);
    private _loadError = signal(false);
    private _vault = signal<PhotoVaultDto | null>(null);
    private _busy = signal(false);
    private _error = signal<string | null>(null);

    // Gallery state
    private _sessions = signal<PhotoCheckInDto[]>([]);
    private _totalSessions = signal(0);
    private _hasMore = signal(false);
    private _galleryLoaded = signal(false);
    private _loadingGallery = signal(false);
    private _loadingMore = signal(false);
    private _galleryError = signal<string | null>(null);

    // Comparator full check-in index & waist measurements
    private _allCheckIns = signal<PhotoCheckInDto[]>([]);
    private _loadingCheckIns = signal(false);
    private _perimeters = signal<EvolutionPoint[]>([]);
    private _perimetersLoaded = false;

    // Upload progress state
    private _uploading = signal(false);
    private _uploadProgress = signal<{ current: number; total: number } | null>(null);

    // Decrypted blob URL cache (key: `${photoId}:${variant}`) + in-flight deduplication
    private readonly urlCache = new Map<string, string>();
    private readonly pendingLoads = new Map<string, Promise<string>>();

    readonly vault = this._vault.asReadonly();
    readonly busy = this._busy.asReadonly();
    readonly error = this._error.asReadonly();

    readonly sessions = this._sessions.asReadonly();
    readonly totalSessions = this._totalSessions.asReadonly();
    readonly hasMore = this._hasMore.asReadonly();
    readonly galleryLoaded = this._galleryLoaded.asReadonly();
    readonly loadingGallery = this._loadingGallery.asReadonly();
    readonly loadingMore = this._loadingMore.asReadonly();
    readonly galleryError = this._galleryError.asReadonly();

    readonly allCheckIns = this._allCheckIns.asReadonly();
    readonly loadingCheckIns = this._loadingCheckIns.asReadonly();
    readonly perimeters = this._perimeters.asReadonly();

    readonly uploading = this._uploading.asReadonly();
    readonly uploadProgress = this._uploadProgress.asReadonly();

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
            if (!this._galleryLoaded()) {
                await this.loadHistory();
            }
            return;
        }

        this._initialized.set(false);
        this._loadError.set(false);
        this._error.set(null);

        try {
            const vault = await firstValueFrom(this.api.getVault());
            this._vault.set(vault);

            if (!vault) {
                // Ensure no stale local key or gallery remains if the vault was reset from another device
                this.resetGalleryState();
                await this.crypto.clearLocalKey();
            } else {
                const restored = await this.crypto.tryRestoreFromDevice();
                if (restored) {
                    await this.loadHistory();
                } else {
                    this.resetGalleryState();
                }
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
            this._sessions.set([]);
            this._totalSessions.set(0);
            this._hasMore.set(false);
            this._galleryLoaded.set(true);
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
            await this.loadHistory();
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
            this.resetGalleryState();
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

    /** Loads the first page of photo check-ins (grouped by UTC day with nearest weight) */
    async loadHistory(): Promise<boolean> {
        this._loadingGallery.set(true);
        this._galleryError.set(null);

        try {
            const page = await firstValueFrom(this.api.getHistory(0, HISTORY_PAGE_SIZE));
            this._sessions.set(page.sessions);
            this._totalSessions.set(page.totalSessions);
            this._hasMore.set(page.hasMore);
            this._galleryLoaded.set(true);
            return true;
        } catch {
            this._galleryError.set('No se ha podido cargar tu galería de fotos');
            return false;
        } finally {
            this._loadingGallery.set(false);
        }
    }

    /** Loads the next page of check-ins and merges without duplicating dates */
    async loadMore(): Promise<boolean> {
        if (this._loadingMore() || !this._hasMore()) {
            return false;
        }

        this._loadingMore.set(true);
        this._galleryError.set(null);

        try {
            const skip = this._sessions().length;
            const page = await firstValueFrom(this.api.getHistory(skip, HISTORY_PAGE_SIZE));
            this._sessions.update((existing) => {
                const seen = new Set(existing.map((s) => s.date));
                const appended = page.sessions.filter((s) => !seen.has(s.date));
                return [...existing, ...appended];
            });
            this._totalSessions.set(page.totalSessions);
            this._hasMore.set(page.hasMore);
            return true;
        } catch {
            this._galleryError.set('No se han podido cargar más check-ins');
            return false;
        } finally {
            this._loadingMore.set(false);
        }
    }

    /**
     * Processes, encrypts and uploads 1 to 3 poses for a check-in date (one request per photo).
     * Reloads the gallery if at least one photo succeeded.
     */
    async uploadCheckIn(
        dateYmd: string,
        files: Partial<Record<PhotoPose, File>>
    ): Promise<UploadCheckInResult> {
        const entries = PHOTO_POSES
            .map((p) => ({ pose: p.key, file: files[p.key] }))
            .filter((entry): entry is { pose: PhotoPose; file: File } => entry.file !== undefined);

        if (entries.length === 0) {
            return { uploaded: [], failed: [], errorMessage: null };
        }

        const takenAt = buildTakenAtUtc(dateYmd);
        const uploaded: PhotoPose[] = [];
        const failed: PhotoPose[] = [];
        let errorMessage: string | null = null;

        this._uploading.set(true);
        this._galleryError.set(null);

        try {
            for (let index = 0; index < entries.length; index++) {
                const { pose, file } = entries[index];
                this._uploadProgress.set({ current: index + 1, total: entries.length });

                try {
                    const processed = await this.processPhoto(file);
                    const encryptedThumb = await this.crypto.encryptBlob(processed.thumb);
                    const encryptedView = await this.crypto.encryptBlob(processed.view);

                    await firstValueFrom(
                        this.api.uploadPhoto({
                            thumb: encryptedThumb,
                            view: encryptedView,
                            takenAt,
                            pose,
                        })
                    );
                    uploaded.push(pose);
                } catch (error) {
                    failed.push(pose);
                    errorMessage = describeUploadError(error);
                }
            }

            if (uploaded.length > 0) {
                await this.loadHistory();
            }
        } finally {
            this._uploading.set(false);
            this._uploadProgress.set(null);
        }

        return { uploaded, failed, errorMessage };
    }

    /** Corrects the date and/or pose of an existing progress photo and refreshes the gallery */
    async correctPhoto(photoId: string, dateYmd: string, pose: PhotoPose): Promise<boolean> {
        this._busy.set(true);
        this._galleryError.set(null);

        try {
            await firstValueFrom(this.api.correctPhoto(photoId, buildTakenAtUtc(dateYmd), pose));
            await this.loadHistory();
            return true;
        } catch {
            this._galleryError.set('No se ha podido actualizar la foto');
            return false;
        } finally {
            this._busy.set(false);
        }
    }

    /** Deletes a progress photo on the server, revokes its object URLs and refreshes the gallery */
    async deletePhoto(photoId: string): Promise<boolean> {
        this._busy.set(true);
        this._galleryError.set(null);

        try {
            await firstValueFrom(this.api.deletePhoto(photoId));
            this.revokePhotoUrls(photoId);
            await this.loadHistory();
            return true;
        } catch {
            this._galleryError.set('No se ha podido borrar la foto');
            return false;
        } finally {
            this._busy.set(false);
        }
    }

    /** Loads the full check-in index (every date) and perimeters evolution for the side-by-side comparator */
    async loadComparatorData(): Promise<void> {
        this._loadingCheckIns.set(true);
        try {
            const checkInsPromise = firstValueFrom(this.api.getCheckIns()).catch(() => this._sessions());
            const perimetersPromise = this.loadPerimetersOnce();

            const [checkIns] = await Promise.all([checkInsPromise, perimetersPromise]);
            this._allCheckIns.set(checkIns);
        } finally {
            this._loadingCheckIns.set(false);
        }
    }

    private async loadPerimetersOnce(): Promise<void> {
        // Reuse perimeters already loaded by the Evolution charts tab when available
        if (this.chartsStore.loaded()) {
            this._perimeters.set(this.chartsStore.perimeters());
            this._perimetersLoaded = true;
            return;
        }
        if (this._perimetersLoaded) {
            return;
        }
        try {
            const points = await firstValueFrom(this.dashboardApi.GetPerimetersEvolution());
            this._perimeters.set(points);
            this._perimetersLoaded = true;
        } catch {
            // Non-critical: comparator still shows photos and weight chips without waist
        }
    }

    /** Returns an already-cached decrypted object URL synchronously, or null if not yet loaded */
    peekPhotoUrl(photoId: string, variant: PhotoFileVariant): string | null {
        return this.urlCache.get(cacheKey(photoId, variant)) ?? null;
    }

    /** Downloads and decrypts a photo blob in memory (for transient client-side operations like AI estimation) */
    async getDecryptedPhotoBlob(photoId: string, variant: PhotoFileVariant): Promise<Blob> {
        const encrypted = await firstValueFrom(this.api.getPhotoFile(photoId, variant));
        return this.crypto.decryptBlob(encrypted);
    }

    /**
     * Downloads, decrypts and creates an object URL for a photo variant.
     * Concurrent requests for the same (photoId, variant) share one HTTP request and one decrypt.
     */
    getPhotoUrl(photoId: string, variant: PhotoFileVariant): Promise<string> {
        const key = cacheKey(photoId, variant);
        const cached = this.urlCache.get(key);
        if (cached) {
            return Promise.resolve(cached);
        }

        const inFlight = this.pendingLoads.get(key);
        if (inFlight) {
            return inFlight;
        }

        const loadPromise = (async () => {
            try {
                const encrypted = await firstValueFrom(this.api.getPhotoFile(photoId, variant));
                const decrypted = await this.crypto.decryptBlob(encrypted);
                const objectUrl = URL.createObjectURL(decrypted);

                // Guard against vault lock/cleanup completing while this request was in flight
                if (!this.crypto.isUnlocked()) {
                    URL.revokeObjectURL(objectUrl);
                    throw new Error('Vault locked during image load');
                }

                this.urlCache.set(key, objectUrl);
                return objectUrl;
            } finally {
                this.pendingLoads.delete(key);
            }
        })();

        this.pendingLoads.set(key, loadPromise);
        return loadPromise;
    }

    /** Revokes object URLs belonging to a single photo (called when deleting that photo) */
    revokePhotoUrls(photoId: string): void {
        for (const variant of ['thumb', 'view'] as const) {
            const key = cacheKey(photoId, variant);
            const url = this.urlCache.get(key);
            if (url) {
                URL.revokeObjectURL(url);
                this.urlCache.delete(key);
            }
        }
    }

    /** Revokes every decrypted object URL held in memory (called when leaving the Photos tab or resetting) */
    revokeAllUrls(): void {
        for (const url of this.urlCache.values()) {
            URL.revokeObjectURL(url);
        }
        this.urlCache.clear();
        this.pendingLoads.clear();
    }

    clearError(): void {
        this._error.set(null);
    }

    clearGalleryError(): void {
        this._galleryError.set(null);
    }

    private resetGalleryState(): void {
        this.revokeAllUrls();
        this._sessions.set([]);
        this._allCheckIns.set([]);
        this._perimeters.set([]);
        this._perimetersLoaded = false;
        this._totalSessions.set(0);
        this._hasMore.set(false);
        this._galleryLoaded.set(false);
        this._galleryError.set(null);
    }
}

function cacheKey(photoId: string, variant: PhotoFileVariant): string {
    return `${photoId}:${variant}`;
}

function describeUploadError(error: unknown): string {
    if (error instanceof PhotoProcessingError) {
        return error.message;
    }
    if (error instanceof HttpErrorResponse) {
        if (error.status === 409) {
            return 'Has alcanzado el límite máximo de 300 fotos de progreso';
        }
        if (error.status === 413) {
            return 'La imagen supera el tamaño máximo permitido';
        }
    }
    return 'No se pudo subir alguna de las fotos. Vuelve a intentarlo';
}
