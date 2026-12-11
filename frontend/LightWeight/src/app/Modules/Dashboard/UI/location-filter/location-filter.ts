import { Component, computed, input, output } from '@angular/core';
import { LocationFilter, TrainingLocationOption } from '../../data/dashboard-api.service';
import { SERIES_COLORS } from '../chart-theme';

/** Color used for sessions without a location in charts and badges */
export const UNASSIGNED_LOCATION_COLOR = '#8a9993';

/** Stable color for a location given its index in the sorted locations list */
export function locationColor(index: number): string {
    return SERIES_COLORS[index % SERIES_COLORS.length];
}

/**
 * Location filter bar ("Todas · Soria · Madrid · Sin ubicación").
 * Renders nothing when the user has at most one location bucket, so single-gym users see zero extra UI
 */
@Component({
    selector: 'app-location-filter',
    standalone: true,
    template: `
      @if (visible()) {
        <div class="flex flex-wrap items-center justify-between gap-3 sm:justify-start">
          <span class="w-20 shrink-0 text-xs font-medium text-soft">Ubicación</span>
          <div class="flex flex-wrap gap-1 rounded-xl border border-line bg-canvas/60 p-1" role="group" aria-label="Filtrar por ubicación">
            <button
              type="button"
              (click)="changed.emit('all')"
              [attr.aria-pressed]="value() === 'all'"
              class="inline-flex items-center gap-1.5 rounded-lg px-3 py-1 text-xs font-medium transition"
              [class]="value() === 'all' ? 'bg-accent text-accent-ink' : 'text-soft hover:bg-surface'"
            >Todas</button>
            @for (loc of locations(); track loc.id; let i = $index) {
              <button
                type="button"
                (click)="changed.emit(loc.id)"
                [attr.aria-pressed]="value() === loc.id"
                class="inline-flex items-center gap-1.5 rounded-lg px-3 py-1 text-xs font-medium transition"
                [class]="value() === loc.id ? 'bg-accent text-accent-ink' : 'text-soft hover:bg-surface'"
              >
                @if (showDots()) {
                  <span
                    class="h-2 w-2 shrink-0 rounded-full"
                    [style.background-color]="colorOf(i)"
                    [class.ring-1]="value() === loc.id"
                    [class.ring-accent-ink]="value() === loc.id"
                  ></span>
                }
                {{ loc.name }}
              </button>
            }
            @if (hasUnassigned()) {
              <button
                type="button"
                (click)="changed.emit('unassigned')"
                [attr.aria-pressed]="value() === 'unassigned'"
                class="inline-flex items-center gap-1.5 rounded-lg px-3 py-1 text-xs font-medium transition"
                [class]="value() === 'unassigned' ? 'bg-accent text-accent-ink' : 'text-soft hover:bg-surface'"
              >
                @if (showDots()) {
                  <span
                    class="h-2 w-2 shrink-0 rounded-full"
                    [style.background-color]="unassignedColor"
                    [class.ring-1]="value() === 'unassigned'"
                    [class.ring-accent-ink]="value() === 'unassigned'"
                  ></span>
                }
                Sin ubicación
              </button>
            }
          </div>
        </div>
      }
    `,
})
export class LocationFilterBar {
    locations = input.required<TrainingLocationOption[]>();
    hasUnassigned = input(false);
    value = input.required<LocationFilter>();
    /** Shows the series color dot next to each location (used in charts where each location is a line) */
    showDots = input(false);
    changed = output<LocationFilter>();

    readonly unassignedColor = UNASSIGNED_LOCATION_COLOR;

    /** Shown only when there are at least 2 distinct buckets (e.g. 2 gyms, or 1 gym + unassigned history) */
    visible = computed(() => {
        const count = this.locations().length;
        return count > 1 || (count === 1 && this.hasUnassigned());
    });

    colorOf(index: number): string {
        return locationColor(index);
    }
}
