import { Component, computed, DestroyRef, inject, OnInit, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { ActivatedRoute, RouterLink } from '@angular/router';
import { provideCharts } from 'ng2-charts';
import { Legend, LinearScale, LineController, LineElement, PointElement, Tooltip } from 'chart.js';
import { ExerciseProgressStore, ProgressScope } from '../../state/exercise-progress.store';
import { ScopeToggle } from '../scope-toggle/scope-toggle';
import { LocationFilterBar, locationColor, UNASSIGNED_LOCATION_COLOR } from '../location-filter/location-filter';
import { ChartSeries, LineChart } from '../line-chart/line-chart';
import { CHART_DEFAULTS, SERIES_COLORS } from '../chart-theme';
import { CHART_PLUGINS } from '../chart-plugins';
import { techniqueLabel, wellbeingLine, ZONE_LABELS, ZONE_ORDER } from '../training-labels';
import { LocationFilter, RepZone } from '../../data/dashboard-api.service';

type FatigueMeasure = 'firstToSecond' | 'firstToLast';
type ProgressionMetric = 'e1rm' | 'bestWeight';

const dayMonth = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short' });
const fullDate = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short', year: 'numeric' });
const number = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 2 });

/** The whole history of one exercise: estimated 1RM and best weight, fatigue between sets by zone, and its last sessions */
@Component({
    selector: 'app-exercise-progress',
    standalone: true,
    imports: [LineChart, RouterLink, ScopeToggle, LocationFilterBar],
    templateUrl: './exercise-progress.html',
    // Chart.js is only downloaded with the components that draw charts
    providers: [provideCharts({ registerables: [LineController, LineElement, PointElement, LinearScale, Tooltip, Legend, ...CHART_PLUGINS], defaults: CHART_DEFAULTS })],
})
export class ExerciseProgressPage implements OnInit {
    store = inject(ExerciseProgressStore);
    private route = inject(ActivatedRoute);
    private destroyRef = inject(DestroyRef);

    readonly zoneLabels = ZONE_LABELS;
    readonly techniqueLabel = techniqueLabel;
    readonly unassignedColor = UNASSIGNED_LOCATION_COLOR;
    fatigueMeasure = signal<FatigueMeasure>('firstToSecond');
    progressionMetric = signal<ProgressionMetric>('e1rm');

    // ---------------------------------------------------------------- Locations

    locations = computed(() => this.store.detail()?.locations ?? []);
    hasUnassigned = computed(() => this.store.detail()?.hasUnassignedLocation ?? false);
    hasMultipleLocations = computed(() => {
        const count = this.locations().length;
        return count > 1 || (count === 1 && this.hasUnassigned());
    });
    /** True when viewing "Todas" with data across multiple gyms: draws 1 line per location with a metric toggle */
    isMultiLocationAllView = computed(() => this.store.locationFilter() === 'all' && this.hasMultipleLocations());

    selectedLocationLabel = computed<string | null>(() => {
        const filter = this.store.locationFilter();
        if (filter === 'all') return null;
        if (filter === 'unassigned') return 'Sin ubicación';
        return this.locations().find(l => l.id === filter)?.name ?? null;
    });

    private locationColorMap = computed(() => new Map(this.locations().map((l, i) => [l.id, locationColor(i)])));

    locationDotColor(locationId: string | null | undefined): string {
        if (!locationId) return UNASSIGNED_LOCATION_COLOR;
        return this.locationColorMap().get(locationId) ?? UNASSIGNED_LOCATION_COLOR;
    }

    // ---------------------------------------------------------------- Estimated 1RM and best weight

    progressionSeries = computed<ChartSeries[]>(() => {
        const progression = this.store.detail()?.progression ?? [];
        const point = (p: (typeof progression)[number], y: number | null, hollow = false) => {
            const locSuffix = p.locationName ? ` · ${p.locationName}` : (this.hasMultipleLocations() ? ' · Sin ubicación' : '');
            return {
                x: Date.parse(p.performedAt),
                y,
                hollow,
                title: `${p.sessionName} · ${dayMonth.format(new Date(p.performedAt))}${locSuffix}`,
                note: hollow ? 'estimación menos precisa' : undefined,
                details: [`${ZONE_LABELS[p.zone]} · ${wellbeingLine(p.sleep, p.doms, p.motivation)}`],
            };
        };

        if (this.isMultiLocationAllView()) {
            const metric = this.progressionMetric();
            const pick = (p: (typeof progression)[number]) => (metric === 'e1rm' ? p.estimatedOneRepMax : p.bestWeight);
            const series: ChartSeries[] = [];

            this.locations().forEach((loc, i) => {
                const pts = progression.filter(p => p.locationId === loc.id && pick(p) !== null);
                if (pts.length === 0) return;
                series.push({
                    label: loc.name,
                    color: locationColor(i),
                    endLabel: true,
                    points: pts.map(p => point(p, pick(p), metric === 'e1rm' && p.lowPrecision)),
                });
            });

            const unassignedPts = progression.filter(p => !p.locationId && pick(p) !== null);
            if (unassignedPts.length > 0) {
                series.push({
                    label: 'Sin ubicación',
                    color: UNASSIGNED_LOCATION_COLOR,
                    lineWidth: 1.75,
                    dashed: true,
                    endLabel: true,
                    points: unassignedPts.map(p => point(p, pick(p), metric === 'e1rm' && p.lowPrecision)),
                });
            }
            return series;
        }

        const series: ChartSeries[] = [];
        if (progression.some(p => p.estimatedOneRepMax !== null))
            series.push({ label: '1RM estimado', color: SERIES_COLORS[0], area: true, quietPoints: true, endLabel: true, points: progression.map(p => point(p, p.estimatedOneRepMax, p.lowPrecision)) });
        if (progression.some(p => p.bestWeight !== null))
            series.push({ label: 'Mejor peso', color: SERIES_COLORS[1], quietPoints: true, endLabel: true, points: progression.map(p => point(p, p.bestWeight)) });
        return series;
    });

    hasLowPrecision = computed(() => {
        if (this.isMultiLocationAllView() && this.progressionMetric() === 'bestWeight') return false;
        return this.store.detail()?.progression.some(p => p.lowPrecision) ?? false;
    });

    hasUnassignedInChart = computed(() =>
        this.isMultiLocationAllView() && (this.store.detail()?.progression.some(p => !p.locationId) ?? false),
    );

    // ---------------------------------------------------------------- Fatigue between sets, by zone

    fatigueSeries = computed<ChartSeries[]>(() => {
        const fatigue = this.store.detail()?.fatigue ?? [];
        const measure = this.fatigueMeasure();
        // Each zone always takes the same color, whatever zones the exercise has
        return ZONE_ORDER
            .map((zone, slot) => ({ zone, slot, points: fatigue.filter(f => f.zone === zone) }))
            .filter(z => z.points.length > 0)
            .map(z => ({
                label: ZONE_LABELS[z.zone],
                color: SERIES_COLORS[z.slot],
                points: z.points.map(f => ({ x: Date.parse(f.performedAt), y: f[measure] })),
            }));
    });

    // ---------------------------------------------------------------- Common

    ngOnInit() {
        // The same component is reused when navigating from one exercise to another
        this.route.paramMap
            .pipe(takeUntilDestroyed(this.destroyRef))
            .subscribe(params => {
                const exerciseId = params.get('exerciseId');
                if (exerciseId) this.store.LoadExercise(exerciseId);
            });
    }

    /** The marks filter is the same as in the list: changing it here also applies when going back */
    changeMarksScope(scope: ProgressScope) {
        const exerciseId = this.route.snapshot.paramMap.get('exerciseId');
        if (exerciseId) this.store.SetMarksScope(scope, exerciseId);
    }

    /** The location filter is also shared with the list */
    changeLocationFilter(filter: LocationFilter) {
        const exerciseId = this.route.snapshot.paramMap.get('exerciseId');
        if (exerciseId) this.store.SetLocationFilter(filter, exerciseId);
    }

    date(value: string): string {
        return fullDate.format(new Date(value));
    }

    zone(zone: RepZone): string {
        return ZONE_LABELS[zone];
    }

    /** "100 kg × 8 @ 8", or "PC × 12 @ 9" for body weight */
    formatSet(set: { weight: number; repetitions: number; rpe: number; isBodyWeight: boolean }): string {
        const load = set.isBodyWeight ? 'PC' : `${number.format(set.weight)} kg`;
        return `${load} × ${set.repetitions} @ ${number.format(set.rpe)}`;
    }
}
