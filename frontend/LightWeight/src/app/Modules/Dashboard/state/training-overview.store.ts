import { computed, inject, Injectable, signal } from '@angular/core';
import { firstValueFrom } from 'rxjs';
import { DashboardApiService, TrainingSessionSummary, WeeklyVolume } from '../data/dashboard-api.service';
import { TrainingApiService } from '../../Training/data/training-api.service';

/** Window shown in the home workload/recovery card */
export type SessionsPeriod = '12' | '24' | 'macrocycle';

/** Data of the training cards of the home: weekly volume and session workload, effort and recovery */
@Injectable({ providedIn: 'root' })
export class TrainingOverviewStore {
    private api = inject(DashboardApiService);
    private trainingApi = inject(TrainingApiService);

    private _volume = signal<WeeklyVolume[]>([]);
    private _sessions = signal<TrainingSessionSummary[]>([]);
    private _loading = signal(false);
    private _loaded = signal(false);
    private _rebuilding = signal(false);
    private _error = signal<string | null>(null);

    volume = this._volume.asReadonly();
    sessions = this._sessions.asReadonly();
    loading = this._loading.asReadonly();
    /** Whether the data has been loaded at least once (to tell "loading" from "empty") */
    loaded = this._loaded.asReadonly();
    rebuilding = this._rebuilding.asReadonly();
    error = this._error.asReadonly();

    // ---------------------------------------------------------------- Period of the sessions card

    /** Active macrocycle of the user; null when there is none (or it could not be read) */
    private _macrocycleId = signal<string | null>(null);
    private _period = signal<SessionsPeriod>('12');
    private sessionsRequest = 0;

    hasMacrocycle = computed(() => this._macrocycleId() !== null);
    /** Active period; falls back to the last 12 sessions when there is no active macrocycle */
    period = computed<SessionsPeriod>(() => (this._period() === 'macrocycle' && !this.hasMacrocycle() ? '12' : this._period()));
    private sessionsMacrocycleId = computed(() => (this.period() === 'macrocycle' ? this._macrocycleId() : null));

    /** Sessions visible in the selected window (12, 24, or every session of the active macrocycle) */
    visibleSessions = computed<TrainingSessionSummary[]>(() => {
        const all = this._sessions();
        const p = this.period();
        if (p === 'macrocycle') return all;
        return all.slice(-(p === '24' ? 24 : 12));
    });

    /** Changes the visible period; switching between 12 and 24 reuses the already loaded history */
    async SetPeriod(period: SessionsPeriod): Promise<boolean> {
        const effective: SessionsPeriod = period === 'macrocycle' && !this.hasMacrocycle() ? '12' : period;
        const previous = this.period();
        if (effective === previous) return true;

        const scopeChanged = (previous === 'macrocycle') !== (effective === 'macrocycle');
        this._period.set(effective);
        if (!scopeChanged) return true;

        const request = ++this.sessionsRequest;
        this._error.set(null);
        try {
            const sessions = await firstValueFrom(this.api.GetTrainingSessions(this.sessionsMacrocycleId()));
            if (request === this.sessionsRequest) this._sessions.set(sessions);
            return true;
        } catch {
            if (request === this.sessionsRequest) this._error.set('No se han podido cargar tus sesiones');
            return false;
        }
    }

    private async LoadMacrocycle() {
        try {
            const current = await firstValueFrom(this.trainingApi.GetCurrentMicrocycle());
            this._macrocycleId.set(current.macrocycleId);
        } catch {
            // Not critical: the chart stays on recent history
            this._macrocycleId.set(null);
        }
    }

    async Load(): Promise<boolean> {
        this._error.set(null);
        this._loading.set(true);
        try {
            // The active macrocycle may have changed since the last visit
            await this.LoadMacrocycle();
            const request = ++this.sessionsRequest;
            const [volume, sessions] = await Promise.all([
                firstValueFrom(this.api.GetTrainingVolume()),
                firstValueFrom(this.api.GetTrainingSessions(this.sessionsMacrocycleId())),
            ]);
            this._volume.set(volume);
            // The period may have been changed meanwhile: its own request brings the sessions
            if (request === this.sessionsRequest) this._sessions.set(sessions);
            this._loaded.set(true);
            return true;
        } catch {
            this._error.set('No se ha podido cargar la evolución de tus entrenamientos');
            return false;
        } finally {
            this._loading.set(false);
        }
    }

    /** Rebuilds the projections from the source modules (the first time, it loads the whole history) and reloads */
    async Rebuild(): Promise<boolean> {
        this._error.set(null);
        this._rebuilding.set(true);
        try {
            await firstValueFrom(this.api.Rebuild());
        } catch {
            this._error.set('No se han podido recalcular las gráficas');
            return false;
        } finally {
            this._rebuilding.set(false);
        }
        return this.Load();
    }
}
