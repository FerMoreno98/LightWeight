import { HttpErrorResponse } from '@angular/common/http';
import { inject, Injectable, signal } from '@angular/core';
import { firstValueFrom, Observable } from 'rxjs';
import {
    ActivityEntry,
    ActivityTemplate,
    CorrectActivityRequest,
    NeatApiService,
    SaveActivityTemplateRequest,
} from '../data/neat-api.service';

@Injectable({ providedIn: 'root' })
export class NeatStore {
    private api = inject(NeatApiService);

    private _templates = signal<ActivityTemplate[]>([]);
    private _caloriesToday = signal(0);
    private _templatesLoaded = signal(false);
    private _history = signal<ActivityEntry[]>([]);
    private _historyLoaded = signal(false);
    private _busyId = signal<string | null>(null);
    private _saving = signal(false);
    private _error = signal<string | null>(null);

    /** Activities of the user with the times of today */
    readonly templates = this._templates.asReadonly();
    readonly templatesLoaded = this._templatesLoaded.asReadonly();
    readonly history = this._history.asReadonly();
    readonly historyLoaded = this._historyLoaded.asReadonly();
    /** Activity whose +1 / -1 is being saved: meanwhile no other tap is accepted */
    readonly busyId = this._busyId.asReadonly();
    readonly saving = this._saving.asReadonly();
    readonly error = this._error.asReadonly();
    readonly caloriesToday = this._caloriesToday.asReadonly();

    async loadTemplates(): Promise<boolean> {
        this._error.set(null);
        return this.fetchTemplates();
    }

    async loadHistory(): Promise<boolean> {
        this._error.set(null);
        return this.fetchHistory();
    }

    /** withHistory: the history is on screen, so it is read again too */
    addOne(templateId: string, withHistory = false): Promise<boolean> {
        return this.count(templateId, () => this.api.addOne(templateId), withHistory);
    }

    removeOne(templateId: string, withHistory = false): Promise<boolean> {
        return this.count(templateId, () => this.api.removeOne(templateId), withHistory);
    }

    /** templateId null: a new activity */
    saveTemplate(templateId: string | null, request: SaveActivityTemplateRequest): Promise<boolean> {
        return this.save(
            () => (templateId ? this.api.updateTemplate(templateId, request) : this.api.createTemplate(request)),
            'No se ha podido guardar la actividad',
            'Ya tienes una actividad con ese nombre',
        );
    }

    deleteTemplate(templateId: string): Promise<boolean> {
        return this.save(() => this.api.deleteTemplate(templateId), 'No se ha podido borrar la actividad');
    }

    correct(entryId: string, request: CorrectActivityRequest): Promise<boolean> {
        return this.save(
            () => this.api.correct(entryId, request),
            'No se ha podido corregir. Revisa que la fecha no sea futura',
            'Ya tienes esa actividad apuntada ese día: corrige aquel registro',
            true,
        );
    }

    deleteEntry(entryId: string): Promise<boolean> {
        return this.save(() => this.api.deleteEntry(entryId), 'No se ha podido borrar el registro', undefined, true);
    }

    clearError(): void {
        this._error.set(null);
    }

    /**
     * The times are read again from the server instead of adding here: a page left open since yesterday
     * would keep adding to yesterday's count, and the day is decided by the server
     */
    private async count(templateId: string, request: () => Observable<unknown>, withHistory: boolean): Promise<boolean> {
        if (this._busyId() !== null) return false;
        this._error.set(null);
        this._busyId.set(templateId);
        try {
            await firstValueFrom(request());
            return await this.reload(withHistory);
        } catch {
            // It may be out of date (e.g. the day has changed): show what the server has before the error
            await this.loadTemplates();
            this._error.set('No se ha podido apuntar. Vuelve a intentarlo');
            return false;
        } finally {
            this._busyId.set(null);
        }
    }

    private async save(request: () => Observable<unknown>, fallback: string, conflict = fallback, withHistory = false): Promise<boolean> {
        if (this._saving()) return false;
        this._error.set(null);
        this._saving.set(true);
        try {
            await firstValueFrom(request());
            // Still saving until it is read again: the buttons would act on old data
            return await this.reload(withHistory);
        } catch (error) {
            this._error.set(error instanceof HttpErrorResponse && error.status === 409 ? conflict : fallback);
            return false;
        } finally {
            this._saving.set(false);
        }
    }

    private async reload(withHistory: boolean): Promise<boolean> {
        this._error.set(null);
        const results = await Promise.all([this.fetchTemplates(), withHistory ? this.fetchHistory() : true]);
        return results.every(ok => ok);
    }

    // The fetch methods never clear the error: when both run together, one that goes well would hide the other's failure

    private async fetchTemplates(): Promise<boolean> {
        try {
            const { caloriesToday, templates } = await firstValueFrom(this.api.getTemplates());
            this._templates.set(templates);
            this._caloriesToday.set(caloriesToday);
            this._templatesLoaded.set(true);
            return true;
        } catch {
            this._error.set('No se han podido cargar tus actividades');
            return false;
        }
    }

    private async fetchHistory(): Promise<boolean> {
        try {
            this._history.set(await firstValueFrom(this.api.getHistory()));
            this._historyLoaded.set(true);
            return true;
        } catch {
            this._error.set('No se ha podido cargar el historial de actividad');
            return false;
        }
    }
}
