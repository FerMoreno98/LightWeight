import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { provideCharts } from 'ng2-charts';
import { BarController, BarElement, Legend, LinearScale, Tooltip } from 'chart.js';
import { SessionsPeriod, TrainingOverviewStore } from '../../state/training-overview.store';
import { TrainingSessionSummary } from '../../data/dashboard-api.service';
import { ChartSeries } from '../line-chart/line-chart';
import { CHART_DEFAULTS, MAX_SERIES, SERIES_COLORS } from '../chart-theme';
import { CHART_PLUGINS } from '../chart-plugins';
import { StackedBarChart } from '../stacked-bar-chart/stacked-bar-chart';
import { SessionLoadChart } from '../session-load-chart/session-load-chart';
import { SeriesSelection } from '../series-selection';
import { MUSCLE_ORDER, muscleLabel } from '../training-labels';

const dayMonth = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short' });
const oneDecimal = new Intl.NumberFormat('es-ES', { minimumFractionDigits: 1, maximumFractionDigits: 1 });
const integer = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 0 });

/** What is shown under the workload chart: how the user arrived (wellbeing) or what they ate (FatSecret diary) */
export type SessionContext = 'wellbeing' | 'nutrition';

/**
 * Overview of the training in the home: session workload (sets and average RPE) paired with recovery (sleep,
 * DOMS, motivation or FatSecret diary), plus weekly volume per muscle group below
 */
@Component({
    selector: 'app-training-overview',
    standalone: true,
    imports: [SessionLoadChart, StackedBarChart],
    templateUrl: './training-overview.html',
    // Chart.js is only downloaded with the components that draw charts (here only StackedBarChart needs it)
    providers: [provideCharts({ registerables: [BarController, BarElement, LinearScale, Tooltip, Legend, ...CHART_PLUGINS], defaults: CHART_DEFAULTS })],
})
export class TrainingOverview implements OnInit {
    store = inject(TrainingOverviewStore);
    readonly maxSeries = MAX_SERIES;
    readonly muscleLabel = muscleLabel;
    readonly periodOptions: { value: SessionsPeriod; label: string }[] = [
        { value: '12', label: 'Últimas 12' },
        { value: '24', label: 'Últimas 24' },
        { value: 'macrocycle', label: 'Macrociclo actual' },
    ];

    // ---------------------------------------------------------------- Weekly volume

    /** Muscle groups trained at least once, in the order of training */
    muscles = computed(() => {
        const trained = new Set(this.store.volume().flatMap(w => Object.keys(w.setsByMuscle)));
        return [...trained].sort((a, b) => MUSCLE_ORDER.indexOf(a.toLowerCase()) - MUSCLE_ORDER.indexOf(b.toLowerCase()));
    });

    /** By default, the muscle group with the most sets */
    private mostTrained = computed(() => {
        const totals = new Map<string, number>();
        for (const week of this.store.volume())
            for (const [muscle, sets] of Object.entries(week.setsByMuscle)) totals.set(muscle, (totals.get(muscle) ?? 0) + sets);
        return [...totals.entries()].sort((a, b) => b[1] - a[1])[0]?.[0];
    });

    muscleSelection = new SeriesSelection(this.muscles, () => this.mostTrained());

    volumeSeries = computed<ChartSeries[]>(() =>
        this.muscleSelection.selected().map(s => ({
            label: muscleLabel(s.key),
            color: SERIES_COLORS[s.slot],
            points: this.store.volume().map(w => ({
                x: Date.parse(w.startedAt),
                y: w.setsByMuscle[s.key] ?? 0,
                title: `Semana ${w.weekNumber} · ${dayMonth.format(new Date(w.startedAt))}`,
            })),
        })),
    );

    // ---------------------------------------------------------------- Workload, effort & recovery

    visibleSessions = computed(() => this.store.visibleSessions());

    private _selectedId = signal<string | null>(null);

    /** Selected session for the detail card; falls back to the latest visible session */
    selectedSession = computed<TrainingSessionSummary | null>(() => {
        const list = this.visibleSessions();
        if (list.length === 0) return null;
        const chosen = this._selectedId();
        return list.find(s => s.sessionId === chosen) ?? list[list.length - 1];
    });

    selectSession(sessionId: string) {
        this._selectedId.set(sessionId);
    }

    // KPI summaries of the visible window
    totalSets = computed(() => this.visibleSessions().reduce((sum, s) => sum + s.totalSets, 0));

    averageRpe = computed<number | null>(() => {
        const rated = this.visibleSessions()
            .map(s => s.averageRpe)
            .filter((v): v is number => v !== null);
        if (rated.length === 0) return null;
        return rated.reduce((sum, v) => sum + v, 0) / rated.length;
    });

    averageSleep = computed<number | null>(() => {
        const list = this.visibleSessions();
        if (list.length === 0) return null;
        return list.reduce((sum, s) => sum + s.sleep, 0) / list.length;
    });

    averageDoms = computed<number | null>(() => {
        const list = this.visibleSessions();
        if (list.length === 0) return null;
        return list.reduce((sum, s) => sum + s.doms, 0) / list.length;
    });

    maxDoms = computed(() => {
        const list = this.visibleSessions();
        return list.length === 0 ? 0 : Math.max(...list.map(s => s.doms));
    });

    latestSession = computed<TrainingSessionSummary | null>(() => {
        const list = this.visibleSessions();
        return list.length ? list[list.length - 1] : null;
    });

    // Context tabs (Wellbeing | Nutrition)
    /** Offered only when at least one loaded session has FatSecret diary data */
    hasNutrition = computed(() => this.store.sessions().some(s => s.nutrition !== null));

    private _context = signal<SessionContext>('wellbeing');
    context = computed<SessionContext>(() => (this.hasNutrition() ? this._context() : 'wellbeing'));

    selectContext(context: SessionContext) {
        this._context.set(context);
    }

    hasVisibleNutrition = computed(() =>
        this.visibleSessions().some(
            s =>
                s.nutrition?.previousDayCalories != null ||
                s.nutrition?.previousDayCarbohydratePerKg != null ||
                s.nutrition?.proteinPerKgLast7Days != null,
        ),
    );

    hasVisibleProtein = computed(() => this.visibleSessions().some(s => s.nutrition?.proteinPerKgLast7Days != null));

    hasSelectedNutrition = computed(() => {
        const n = this.selectedSession()?.nutrition;
        if (!n) return false;
        return (
            n.previousDayCalories != null ||
            n.previousDayCarbohydratePerKg != null ||
            n.sameDayCalories != null ||
            n.proteinPerKgLast7Days != null
        );
    });

    /** Grid template columns aligned with the visible sessions; nutrition cells keep slightly wider minimum width for 4-digit kcal */
    wellbeingGridColumns = computed(() => `minmax(4.2rem, auto) repeat(${this.visibleSessions().length}, minmax(1.65rem, 1fr))`);
    nutritionGridColumns = computed(() => `minmax(4.5rem, auto) repeat(${this.visibleSessions().length}, minmax(2.45rem, 1fr))`);

    // ---------------------------------------------------------------- Formatting & semantic colors

    formatDate(iso: string): string {
        return dayMonth.format(new Date(iso));
    }

    formatOneDecimal(value: number | null): string {
        return value === null ? '—' : oneDecimal.format(value);
    }

    formatKcal(value: number | null): string {
        return value === null ? '—' : integer.format(value);
    }

    sleepBg(value: number): string {
        if (value >= 8) return 'rgba(57, 135, 229, 0.36)';
        if (value >= 6) return 'rgba(57, 135, 229, 0.20)';
        return 'rgba(230, 103, 103, 0.26)';
    }

    domsBg(value: number): string {
        if (value <= 2) return 'rgba(61, 220, 151, 0.22)';
        if (value <= 4) return 'rgba(245, 192, 74, 0.24)';
        return 'rgba(217, 89, 38, 0.36)';
    }

    domsTextClass(value: number): string {
        if (value <= 2) return 'text-accent';
        if (value <= 4) return 'text-warning';
        return 'text-[#f08e6d]';
    }

    motivationBg(value: number): string {
        if (value >= 8) return 'rgba(25, 158, 112, 0.36)';
        if (value >= 6) return 'rgba(25, 158, 112, 0.20)';
        return 'rgba(230, 103, 103, 0.26)';
    }

    proteinBg(value: number): string {
        if (value >= 1.6 && value <= 2.2) return 'rgba(61, 220, 151, 0.24)';
        if (value < 1.6) return 'rgba(245, 192, 74, 0.24)';
        return 'rgba(95, 179, 217, 0.26)';
    }

    // ---------------------------------------------------------------- Lifecycle

    ngOnInit() {
        // Always reload: picks up the session just finished
        this.store.Load();
    }

    rebuild() {
        this.store.Rebuild();
    }
}
