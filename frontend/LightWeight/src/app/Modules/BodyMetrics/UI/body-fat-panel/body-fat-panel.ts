import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
    BODY_FAT_SOURCES,
    BodyFatEntry,
    BodyFatSource,
    bodyFatSourceLabel,
    SaveBodyFatRequest,
} from '../../data/body-fat-api.service';
import { BodyFatStore } from '../../state/body-fat.store';
import { buildTakenAtUtc, todayLocalYmd } from '../photos-panel/photo-utils';

const dateFormatter = new Intl.DateTimeFormat('es-ES', { day: 'numeric', month: 'short', year: 'numeric' });
const numFormatter = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 1 });

@Component({
    selector: 'app-body-fat-panel',
    standalone: true,
    imports: [FormsModule],
    templateUrl: './body-fat-panel.html',
})
export class BodyFatPanel implements OnInit {
    protected readonly store = inject(BodyFatStore);
    protected readonly sources = BODY_FAT_SOURCES;
    protected readonly sourceLabel = bodyFatSourceLabel;

    // Form state
    editingId = signal<string | null>(null);
    measuredDate = signal(todayLocalYmd());
    percentage = signal<number | null>(null);
    source = signal<BodyFatSource>('Bioimpedance');
    minPercentage = signal<number | null>(null);
    maxPercentage = signal<number | null>(null);
    reliabilityScore = signal<number | null>(null);
    notes = signal('');
    formError = signal<string | null>(null);

    // Inline delete confirmation
    confirmDeleteId = signal<string | null>(null);

    readonly isEditing = computed(() => this.editingId() !== null);

    ngOnInit(): void {
        if (!this.store.loaded()) {
            void this.store.loadHistory();
        }
    }

    formatDate(iso: string): string {
        return dateFormatter.format(new Date(iso));
    }

    formatPercent(value: number): string {
        return `${numFormatter.format(value)} %`;
    }

    reliabilityBadgeClass(score: number): string {
        if (score >= 80) return 'border-accent/35 bg-accent/12 text-accent';
        if (score >= 55) return 'border-warning/35 bg-warning/12 text-warning';
        return 'border-danger/35 bg-danger/12 text-danger';
    }

    reliabilityLabel(score: number): string {
        if (score >= 80) return 'Alta';
        if (score >= 55) return 'Media';
        return 'Baja';
    }

    startEdit(entry: BodyFatEntry): void {
        this.store.clearError();
        this.formError.set(null);
        this.confirmDeleteId.set(null);
        this.editingId.set(entry.id);
        this.measuredDate.set(entry.measuredAt.slice(0, 10));
        this.percentage.set(entry.percentage);
        this.source.set(entry.source);
        this.minPercentage.set(entry.minPercentage);
        this.maxPercentage.set(entry.maxPercentage);
        this.reliabilityScore.set(entry.reliabilityScore);
        this.notes.set(entry.notes ?? '');
    }

    cancelEdit(): void {
        this.editingId.set(null);
        this.measuredDate.set(todayLocalYmd());
        this.percentage.set(null);
        this.source.set('Bioimpedance');
        this.minPercentage.set(null);
        this.maxPercentage.set(null);
        this.reliabilityScore.set(null);
        this.notes.set('');
        this.formError.set(null);
        this.store.clearError();
    }

    async submit(): Promise<void> {
        this.formError.set(null);
        this.store.clearError();

        const pct = this.percentage();
        if (pct === null || !Number.isFinite(pct) || pct < 3 || pct > 60) {
            this.formError.set('Introduce un porcentaje de grasa entre 3 % y 60 %');
            return;
        }

        const min = this.minPercentage();
        const max = this.maxPercentage();
        if ((min !== null) !== (max !== null)) {
            this.formError.set('Si indicas rango, rellena tanto el mínimo como el máximo');
            return;
        }
        if (min !== null && max !== null && (min > pct || pct > max)) {
            this.formError.set('El rango debe cumplir mínimo ≤ porcentaje ≤ máximo');
            return;
        }

        const reliability = this.reliabilityScore();
        if (reliability !== null && (reliability < 0 || reliability > 100)) {
            this.formError.set('La fiabilidad debe estar entre 0 y 100');
            return;
        }

        const trimmedNotes = this.notes().trim();
        if (trimmedNotes.length > 800) {
            this.formError.set('Las notas no pueden superar los 800 caracteres');
            return;
        }

        const payload: SaveBodyFatRequest = {
            measuredAt: buildTakenAtUtc(this.measuredDate()),
            percentage: pct,
            source: this.source(),
            minPercentage: min,
            maxPercentage: max,
            reliabilityScore: reliability !== null ? Math.round(reliability) : null,
            notes: trimmedNotes.length > 0 ? trimmedNotes : null,
        };

        const editId = this.editingId();
        const ok = editId ? await this.store.correct(editId, payload) : await this.store.register(payload);
        if (ok) {
            this.cancelEdit();
        }
    }

    async confirmDelete(id: string): Promise<void> {
        const ok = await this.store.delete(id);
        if (ok) {
            this.confirmDeleteId.set(null);
            if (this.editingId() === id) {
                this.cancelEdit();
            }
        }
    }
}
