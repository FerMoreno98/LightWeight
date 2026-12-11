import { Component, computed, input, output } from '@angular/core';
import { TrainingSessionSummary } from '../../data/dashboard-api.service';

const dayMonth = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short' });
const oneDecimal = new Intl.NumberFormat('es-ES', { minimumFractionDigits: 1, maximumFractionDigits: 1 });

const VIEW_W = 820;
const VIEW_H = 200;
const PAD_L = 42;
const PAD_R = 16;
const PAD_T = 22;
const PAD_B = 34;
const PLOT_W = VIEW_W - PAD_L - PAD_R;
const PLOT_H = VIEW_H - PAD_T - PAD_B;

interface ChartBar {
    sessionId: string;
    cx: number;
    colX: number;
    colW: number;
    barX: number;
    barY: number;
    barW: number;
    barH: number;
    rpeY: number | null;
    rpeLabel: string | null;
    dayLabel: string;
    shortName: string;
    showDateTick: boolean;
    showShortName: boolean;
    showRpeLabel: boolean;
    selected: boolean;
    ariaLabel: string;
}

/**
 * Workload and effort per session on a categorical (evenly spaced) axis: bars for total sets and an overlaid
 * line for average RPE. Clicking or activating a column selects that session for the detail panel below
 */
@Component({
    selector: 'app-session-load-chart',
    standalone: true,
    template: `
        <div class="w-full">
            <svg
                [attr.viewBox]="viewBox"
                class="block w-full overflow-visible select-none"
                role="img"
                [attr.aria-label]="ariaLabel()"
            >
                @for (tick of yTicks(); track tick.value) {
                    <line
                        [attr.x1]="padL"
                        [attr.x2]="plotRight"
                        [attr.y1]="tick.y"
                        [attr.y2]="tick.y"
                        stroke="rgba(163, 177, 171, 0.12)"
                    />
                    <text
                        [attr.x]="padL - 8"
                        [attr.y]="tick.y + 4"
                        text-anchor="end"
                        fill="var(--color-subtle)"
                        font-family="var(--font-display)"
                        font-size="12"
                    >
                        {{ tick.value }} s
                    </text>
                }

                @for (bar of bars(); track bar.sessionId) {
                    <g
                        class="cursor-pointer outline-none"
                        role="button"
                        tabindex="0"
                        [attr.aria-label]="bar.ariaLabel"
                        [attr.aria-pressed]="bar.selected"
                        (click)="selected.emit(bar.sessionId)"
                        (keydown.enter)="selected.emit(bar.sessionId)"
                        (keydown.space)="$event.preventDefault(); selected.emit(bar.sessionId)"
                    >
                        <rect
                            [attr.x]="bar.colX"
                            [attr.y]="padT"
                            [attr.width]="bar.colW"
                            [attr.height]="plotH"
                            rx="5"
                            [attr.fill]="bar.selected ? 'rgba(61, 220, 151, 0.08)' : 'transparent'"
                        />
                        <rect
                            [attr.x]="bar.barX"
                            [attr.y]="bar.barY"
                            [attr.width]="bar.barW"
                            [attr.height]="bar.barH"
                            rx="4"
                            [attr.fill]="bar.selected ? 'var(--color-accent)' : 'rgba(61, 220, 151, 0.34)'"
                        />
                        @if (bar.showDateTick) {
                            <text
                                [attr.x]="bar.cx"
                                [attr.y]="dateY"
                                text-anchor="middle"
                                [attr.fill]="bar.selected ? 'var(--color-fg)' : 'var(--color-muted)'"
                                font-family="var(--font-display)"
                                [attr.font-weight]="bar.selected ? 700 : 500"
                                font-size="12.5"
                            >
                                {{ bar.dayLabel }}
                            </text>
                        }
                        @if (bar.showShortName) {
                            <text
                                [attr.x]="bar.cx"
                                [attr.y]="nameY"
                                text-anchor="middle"
                                fill="var(--color-subtle)"
                                font-size="9.5"
                            >
                                {{ bar.shortName }}
                            </text>
                        }
                    </g>
                }

                @if (rpePath()) {
                    <path
                        [attr.d]="rpePath()"
                        fill="none"
                        stroke="var(--color-warning)"
                        stroke-width="2.2"
                        stroke-linejoin="round"
                        stroke-linecap="round"
                        class="pointer-events-none"
                    />
                }

                @for (bar of bars(); track bar.sessionId) {
                    @if (bar.rpeY !== null) {
                        <circle
                            [attr.cx]="bar.cx"
                            [attr.cy]="bar.rpeY"
                            [attr.r]="bar.selected ? 5.5 : 3.5"
                            fill="var(--color-warning)"
                            stroke="var(--color-surface)"
                            stroke-width="2"
                            class="pointer-events-none"
                        />
                        @if (bar.showRpeLabel && bar.rpeLabel) {
                            <text
                                [attr.x]="bar.cx"
                                [attr.y]="bar.rpeY - 8"
                                text-anchor="middle"
                                fill="var(--color-warning)"
                                font-family="var(--font-display)"
                                font-weight="600"
                                font-size="11.5"
                                class="pointer-events-none"
                            >
                                {{ bar.rpeLabel }}
                            </text>
                        }
                    }
                }
            </svg>

            <div class="mt-2 flex flex-wrap items-center justify-center gap-4 text-xs text-muted">
                <span class="inline-flex items-center gap-1.5">
                    <span class="h-2 w-2 rounded-full bg-accent/80"></span>
                    Series de la sesión
                </span>
                @if (hasRpe()) {
                    <span class="inline-flex items-center gap-1.5">
                        <span class="h-2 w-2 rounded-full bg-warning"></span>
                        RPE medio
                    </span>
                }
            </div>
        </div>
    `,
})
export class SessionLoadChart {
    sessions = input.required<TrainingSessionSummary[]>();
    selectedId = input<string | null>(null);
    ariaLabel = input('Series totales y RPE medio por sesión');
    selected = output<string>();

    readonly viewBox = `0 0 ${VIEW_W} ${VIEW_H}`;
    readonly padL = PAD_L;
    readonly padT = PAD_T;
    readonly plotH = PLOT_H;
    readonly plotRight = VIEW_W - PAD_R;
    readonly dateY = VIEW_H - 14;
    readonly nameY = VIEW_H - 2;

    private maxSets = computed(() => {
        const peak = Math.max(0, ...this.sessions().map(s => s.totalSets));
        return Math.max(16, Math.ceil((peak + 2) / 4) * 4);
    });

    private rpeRange = computed(() => {
        const rpes = this.sessions()
            .map(s => s.averageRpe)
            .filter((v): v is number => v !== null);
        const minObserved = rpes.length ? Math.min(...rpes) : 7;
        const min = Math.max(4, Math.min(6.8, Math.floor((minObserved - 0.5) * 2) / 2));
        return { min, max: 10.2 };
    });

    hasRpe = computed(() => this.sessions().some(s => s.averageRpe !== null));

    yTicks = computed(() => {
        const max = this.maxSets();
        const step = max / 4;
        return [max, step * 3, step * 2, step, 0].map(value => ({
            value: Math.round(value),
            y: Number((PAD_T + ((max - value) / max) * PLOT_H).toFixed(1)),
        }));
    });

    bars = computed<ChartBar[]>(() => {
        const list = this.sessions();
        if (list.length === 0) return [];
        const maxSets = this.maxSets();
        const { min: rpeMin, max: rpeMax } = this.rpeRange();
        const step = PLOT_W / list.length;
        const barW = Math.min(36, Math.max(8, step * 0.44));
        const selectedId = this.selectedId();
        const dense = list.length > 14;
        const zeroY = PAD_T + PLOT_H;

        return list.map((s, i) => {
            const cx = PAD_L + step * (i + 0.5);
            const barY = PAD_T + ((maxSets - s.totalSets) / maxSets) * PLOT_H;
            const barH = Math.max(s.totalSets > 0 ? 3 : 0, zeroY - barY);
            const rpeY = s.averageRpe !== null ? PAD_T + ((rpeMax - s.averageRpe) / (rpeMax - rpeMin)) * PLOT_H : null;
            const dayLabel = dayMonth.format(new Date(s.startedAt));
            const isSelected = s.sessionId === selectedId;
            const rpeLabel = s.averageRpe !== null ? oneDecimal.format(s.averageRpe) : null;
            const showDateTick = !dense || i % 2 === 0 || i === list.length - 1 || isSelected;
            return {
                sessionId: s.sessionId,
                cx: Number(cx.toFixed(1)),
                colX: Number((cx - step / 2).toFixed(1)),
                colW: Number(step.toFixed(1)),
                barX: Number((cx - barW / 2).toFixed(1)),
                barY: Number(barY.toFixed(1)),
                barW: Number(barW.toFixed(1)),
                barH: Number(barH.toFixed(1)),
                rpeY: rpeY !== null ? Number(rpeY.toFixed(1)) : null,
                rpeLabel,
                dayLabel,
                shortName: shortenName(s.name),
                showDateTick,
                showShortName: !dense,
                showRpeLabel: !dense || isSelected,
                selected: isSelected,
                ariaLabel: `${s.name}, ${dayLabel}: ${s.totalSets} series${rpeLabel ? `, RPE medio ${rpeLabel}` : ''}`,
            };
        });
    });

    /** Continuous polyline segments for sessions with an average RPE, skipping gaps cleanly */
    rpePath = computed(() => {
        const segments: string[] = [];
        let open = false;
        let pointsInCurrent = 0;
        let current = '';

        for (const bar of this.bars()) {
            if (bar.rpeY === null) {
                if (pointsInCurrent >= 2) segments.push(current);
                open = false;
                pointsInCurrent = 0;
                current = '';
                continue;
            }
            current += open ? ` L ${bar.cx} ${bar.rpeY}` : `M ${bar.cx} ${bar.rpeY}`;
            open = true;
            pointsInCurrent++;
        }
        if (pointsInCurrent >= 2) segments.push(current);
        return segments.join(' ');
    });
}

function shortenName(name: string): string {
    const trimmed = name.trim();
    if (trimmed.length <= 10) return trimmed;
    return `${trimmed.slice(0, 9).trimEnd()}…`;
}
