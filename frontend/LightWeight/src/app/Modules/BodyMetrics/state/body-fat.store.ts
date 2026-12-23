import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import {
    BodyFatApiService,
    BodyFatEntry,
    BodyFatEstimationQuota,
    EstimateBodyFatFromPhotosParams,
    EstimateBodyFatFromPhotosResult,
    SaveBodyFatRequest,
} from '../data/body-fat-api.service';

@Injectable({ providedIn: 'root' })
export class BodyFatStore {
    private api = inject(BodyFatApiService);

    private _history = signal<BodyFatEntry[]>([]);
    private _loaded = signal(false);
    private _loading = signal(false);
    private _saving = signal(false);
    private _error = signal<string | null>(null);

    private _quota = signal<BodyFatEstimationQuota | null>(null);
    private _loadingQuota = signal(false);
    private _estimating = signal(false);
    private _estimationError = signal<string | null>(null);

    readonly history = this._history.asReadonly();
    readonly loaded = this._loaded.asReadonly();
    readonly loading = this._loading.asReadonly();
    readonly saving = this._saving.asReadonly();
    readonly error = this._error.asReadonly();

    readonly quota = this._quota.asReadonly();
    readonly loadingQuota = this._loadingQuota.asReadonly();
    readonly estimating = this._estimating.asReadonly();
    readonly estimationError = this._estimationError.asReadonly();

    async loadHistory(): Promise<boolean> {
        this._error.set(null);
        this._loading.set(true);
        try {
            const entries = await firstValueFrom(this.api.getHistory());
            this._history.set(entries);
            this._loaded.set(true);
            return true;
        } catch {
            this._error.set('No se ha podido cargar el historial de porcentaje graso');
            return false;
        } finally {
            this._loading.set(false);
        }
    }

    async loadQuota(): Promise<BodyFatEstimationQuota | null> {
        this._loadingQuota.set(true);
        try {
            const quota = await firstValueFrom(this.api.getQuota());
            this._quota.set(quota);
            return quota;
        } catch {
            // Non-blocking: AI estimation stays hidden when quota cannot be loaded
            return null;
        } finally {
            this._loadingQuota.set(false);
        }
    }

    async register(request: SaveBodyFatRequest): Promise<boolean> {
        this._error.set(null);
        this._saving.set(true);
        try {
            await firstValueFrom(this.api.register(request));
        } catch (error) {
            this._error.set(describeSaveError(error, 'No se ha podido registrar el porcentaje graso'));
            return false;
        } finally {
            this._saving.set(false);
        }
        return this.loadHistory();
    }

    async correct(measurementId: string, request: SaveBodyFatRequest): Promise<boolean> {
        this._error.set(null);
        this._saving.set(true);
        try {
            await firstValueFrom(this.api.correct(measurementId, request));
        } catch (error) {
            this._error.set(describeSaveError(error, 'No se ha podido actualizar el registro'));
            return false;
        } finally {
            this._saving.set(false);
        }
        return this.loadHistory();
    }

    async delete(measurementId: string): Promise<boolean> {
        this._error.set(null);
        this._saving.set(true);
        try {
            await firstValueFrom(this.api.delete(measurementId));
        } catch {
            this._error.set('No se ha podido borrar el registro');
            return false;
        } finally {
            this._saving.set(false);
        }
        return this.loadHistory();
    }

    async estimateFromPhotos(
        params: EstimateBodyFatFromPhotosParams
    ): Promise<EstimateBodyFatFromPhotosResult | null> {
        this._estimationError.set(null);
        this._estimating.set(true);
        try {
            const result = await firstValueFrom(this.api.estimateFromPhotos(params));
            this._quota.update((current) =>
                current
                    ? {
                          ...current,
                          remainingThisMonth: result.remainingThisMonth,
                          usedThisMonth: Math.max(0, current.monthlyLimit - result.remainingThisMonth),
                      }
                    : current
            );
            return result;
        } catch (error) {
            this._estimationError.set(describeEstimationError(error));
            return null;
        } finally {
            this._estimating.set(false);
        }
    }

    clearError(): void {
        this._error.set(null);
    }

    clearEstimationError(): void {
        this._estimationError.set(null);
    }
}

function describeSaveError(error: unknown, fallback: string): string {
    if (error instanceof HttpErrorResponse && typeof error.error?.detail === 'string') {
        return error.error.detail;
    }
    return `${fallback}. Revisa que los valores sean coherentes y la fecha no sea futura`;
}

function describeEstimationError(error: unknown): string {
    if (error instanceof HttpErrorResponse) {
        if (typeof error.error?.detail === 'string' && error.error.detail.trim().length > 0) {
            return error.error.detail;
        }
        if (error.status === 429) {
            return 'Has alcanzado el límite de estimaciones con IA de este mes';
        }
        if (error.status === 503) {
            return 'El servicio de estimación con IA no está disponible en este momento';
        }
    }
    return 'No se pudo completar la estimación con IA. Vuelve a intentarlo más tarde';
}
