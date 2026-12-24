import { Component, computed, ElementRef, inject, OnInit, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ConfirmDialog } from '../../../../Shared/confirm-dialog/confirm-dialog';
import { ActivityEntry, ActivityTemplate } from '../../data/neat-api.service';
import { NeatStore } from '../../state/neat.store';
import { ActivityCard } from '../activity-card/activity-card';

// The dates are calendar days: read and written in UTC so the time zone never moves them
const dayFormatter = new Intl.DateTimeFormat('es-ES', { weekday: 'short', day: 'numeric', month: 'short', timeZone: 'UTC' });
const kcal = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 0 });
/** Day of the user (Europe/Madrid, like the server) as YYYY-MM-DD */
const isoDay = new Intl.DateTimeFormat('sv-SE', { timeZone: 'Europe/Madrid' });

/** Same limits as the domain */
const MAX_CALORIES = 5000;
const MAX_MINUTES = 1440;
const MAX_TIMES = 100;

function between(value: number | null, max: number): value is number {
    return value !== null && Number.isInteger(value) && value >= 1 && value <= max;
}

/** Activities outside training: create them, log them today and correct the recent days */
@Component({
    selector: 'app-activity-page',
    standalone: true,
    imports: [FormsModule, ActivityCard, ConfirmDialog],
    templateUrl: './activity-page.html',
})
export class ActivityPage implements OnInit {
    protected readonly store = inject(NeatStore);
    protected readonly maxCalories = MAX_CALORIES;
    protected readonly maxMinutes = MAX_MINUTES;
    protected readonly maxTimes = MAX_TIMES;

    // Activity being created or edited
    templateId = signal<string | null>(null);
    name = signal('');
    calories = signal<number | null>(null);
    minutes = signal<number | null>(null);
    description = signal('');
    formError = signal<string | null>(null);
    private nameInput = viewChild<ElementRef<HTMLInputElement>>('nameInput');

    // Entry of the history being corrected
    entryId = signal<string | null>(null);
    entryDate = signal('');
    entryTimes = signal<number | null>(null);
    entryCalories = signal<number | null>(null);
    entryValid = computed(() =>
        this.entryDate() !== '' && this.entryDate() <= this.today() && between(this.entryTimes(), MAX_TIMES) && between(this.entryCalories(), MAX_CALORIES));

    deletingTemplate = signal<ActivityTemplate | null>(null);
    deletingEntry = signal<ActivityEntry | null>(null);

    ngOnInit(): void {
        void this.store.loadHistory();
    }

    today(): string {
        return isoDay.format(new Date());
    }

    formatDay(date: string): string {
        return date === this.today() ? 'Hoy' : dayFormatter.format(new Date(`${date}T00:00:00Z`));
    }

    format(value: number): string {
        return kcal.format(value);
    }

    /** An empty number input is null, not 0 */
    toNumber(value: number | string | null): number | null {
        return value === '' || value === null ? null : Number(value);
    }

    // ---------------------------------------------------------------- Activities

    startEdit(template: ActivityTemplate): void {
        this.store.clearError();
        this.formError.set(null);
        this.templateId.set(template.id);
        this.name.set(template.name);
        this.calories.set(template.caloriesPerTime);
        this.minutes.set(template.minutesPerTime);
        this.description.set(template.description ?? '');
        // On a phone the form is below the list
        this.nameInput()?.nativeElement.focus();
    }

    resetForm(): void {
        this.formError.set(null);
        this.templateId.set(null);
        this.name.set('');
        this.calories.set(null);
        this.minutes.set(null);
        this.description.set('');
    }

    async saveTemplate(): Promise<void> {
        const name = this.name().trim();
        const calories = this.calories();
        const minutes = this.minutes();
        if (!name) {
            this.formError.set('Ponle un nombre');
            return;
        }
        if (!between(calories, MAX_CALORIES)) {
            this.formError.set(`Las kcal deben ser un número entero entre 1 y ${kcal.format(MAX_CALORIES)}`);
            return;
        }
        if (minutes !== null && !between(minutes, MAX_MINUTES)) {
            this.formError.set('Los minutos deben ser un número entero mayor que cero');
            return;
        }
        this.formError.set(null);
        const ok = await this.store.saveTemplate(this.templateId(), {
            name, caloriesPerTime: calories, minutesPerTime: minutes, description: this.description().trim() || null,
        });
        if (ok) this.resetForm();
    }

    async confirmDeleteTemplate(): Promise<void> {
        const template = this.deletingTemplate();
        if (!template) return;
        const ok = await this.store.deleteTemplate(template.id);
        if (ok && this.templateId() === template.id) this.resetForm();
        this.deletingTemplate.set(null);
    }

    // ---------------------------------------------------------------- History

    startCorrection(entry: ActivityEntry): void {
        this.store.clearError();
        this.entryId.set(entry.id);
        this.entryDate.set(entry.date);
        this.entryTimes.set(entry.times);
        this.entryCalories.set(entry.caloriesPerTime);
    }

    async saveCorrection(): Promise<void> {
        const id = this.entryId();
        if (!id || !this.entryValid()) return;
        const ok = await this.store.correct(id, {
            date: this.entryDate(), times: this.entryTimes()!, caloriesPerTime: this.entryCalories()!,
        });
        if (ok) this.entryId.set(null);
    }

    async confirmDeleteEntry(): Promise<void> {
        const entry = this.deletingEntry();
        if (!entry) return;
        await this.store.deleteEntry(entry.id);
        this.deletingEntry.set(null);
    }
}
