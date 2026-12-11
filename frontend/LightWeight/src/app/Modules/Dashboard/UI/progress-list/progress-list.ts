import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { RouterLink } from '@angular/router';
import { ExerciseProgressStore } from '../../state/exercise-progress.store';
import { ExerciseSummary } from '../../data/dashboard-api.service';
import { formatValue } from '../time-chart-options';

const DAY_MS = 24 * 60 * 60 * 1000;
const kg = new Intl.NumberFormat('es-ES', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
/** Trends within ±this percentage count as stable in the summary card */
export const STABLE_BAND = 2;

export type TrendFilter = 'all' | 'up' | 'down' | 'none';

/** Progreso: strength status snapshot + every exercise the user has performed, with its current estimated 1RM and trend */
@Component({
    selector: 'app-progress-list',
    standalone: true,
    imports: [RouterLink],
    templateUrl: './progress-list.html',
})
export class ProgressList implements OnInit {
    store = inject(ExerciseProgressStore);
    search = signal('');
    trendFilter = signal<TrendFilter>('all');

    // ---------------------------------------------------------------- Strength status snapshot (Option D)

    comparedExercises = computed(() => this.store.exercises().filter(e => e.trend !== null));

    upExercises = computed(() =>
        this.comparedExercises()
            .filter(e => e.trend! >= STABLE_BAND)
            .sort((a, b) => b.trend! - a.trend!),
    );

    stableExercises = computed(() => this.comparedExercises().filter(e => Math.abs(e.trend!) < STABLE_BAND));

    downExercises = computed(() =>
        this.comparedExercises()
            .filter(e => e.trend! <= -STABLE_BAND)
            .sort((a, b) => a.trend! - b.trend!),
    );

    withoutTrendCount = computed(() => this.store.exercises().length - this.comparedExercises().length);

    topUp = computed(() => this.upExercises().slice(0, 4));
    topDown = computed(() => this.downExercises().slice(0, 4));

    upPercent = computed(() => this.share(this.upExercises().length));
    stablePercent = computed(() => this.share(this.stableExercises().length));
    downPercent = computed(() => this.share(this.downExercises().length));

    // ---------------------------------------------------------------- Filtered exercise list

    /** Combines the quick trend filter chip with accent-insensitive text search */
    exercises = computed<ExerciseSummary[]>(() => {
        const filter = this.trendFilter();
        const term = normalize(this.search().trim());
        return this.store.exercises().filter(e => {
            if (filter === 'up' && !(e.trend !== null && e.trend >= STABLE_BAND)) return false;
            if (filter === 'down' && !(e.trend !== null && e.trend <= -STABLE_BAND)) return false;
            if (filter === 'none' && e.trend !== null) return false;
            if (term && !normalize(e.name).includes(term)) return false;
            return true;
        });
    });

    ngOnInit() {
        this.store.LoadExercises();
    }

    setTrendFilter(filter: TrendFilter) {
        this.trendFilter.set(filter);
    }

    daysAgo(date: string): string {
        const days = Math.floor((Date.now() - Date.parse(date)) / DAY_MS);
        if (days <= 0) return 'hoy';
        if (days === 1) return 'ayer';
        return `hace ${days} días`;
    }

    oneRepMax(value: number): string {
        return `${kg.format(value)} kg`;
    }

    /** "↑ +2,5 %", "↓ −1,8 %" or "= 0 %": arrow and number, so it never depends on the color alone */
    trend(value: number): string {
        const arrow = value > 0 ? '↑' : value < 0 ? '↓' : '=';
        return `${arrow} ${formatValue(value, '%', true)}`;
    }

    signedPercent(value: number): string {
        return formatValue(value, '%', true);
    }

    trendClass(value: number): string {
        return value > 0 ? 'text-info' : value < 0 ? 'text-danger' : 'text-muted';
    }

    private share(count: number): number {
        const total = this.comparedExercises().length;
        return total === 0 ? 0 : Math.round((count / total) * 1000) / 10;
    }
}

function normalize(text: string): string {
    return text.normalize('NFD').replace(/[\u0300-\u036f]/g, '').toLowerCase();
}
