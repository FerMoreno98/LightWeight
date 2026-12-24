import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { ActivityEntry, ActivityTemplate, NeatApiService } from '../data/neat-api.service';
import { NeatStore } from './neat.store';

describe('NeatStore', () => {
    const protocol: ActivityTemplate = {
        id: 't-1', name: 'Protocolo teletrabajo', caloriesPerTime: 40, minutesPerTime: 5, description: null, timesToday: 1, caloriesToday: 40,
    };
    const entry: ActivityEntry = {
        id: 'l-1', date: '2026-12-24', name: 'Protocolo teletrabajo', times: 1, caloriesPerTime: 40, minutesPerTime: 5, totalCalories: 40,
    };
    const request = { name: 'Fútbol', caloriesPerTime: 600, minutesPerTime: null, description: null };

    function setup(overrides: Partial<Record<keyof NeatApiService, unknown>> = {}) {
        const api = {
            getTemplates: vi.fn(() => of({ caloriesToday: 40, templates: [protocol] })),
            createTemplate: vi.fn(() => of({ id: 't-2' })),
            updateTemplate: vi.fn(() => of(void 0)),
            deleteTemplate: vi.fn(() => of(void 0)),
            addOne: vi.fn(() => of({ timesToday: 2 })),
            removeOne: vi.fn(() => of({ timesToday: 0 })),
            getHistory: vi.fn(() => of([entry])),
            correct: vi.fn(() => of(void 0)),
            deleteEntry: vi.fn(() => of(void 0)),
            ...overrides,
        };
        TestBed.configureTestingModule({ providers: [{ provide: NeatApiService, useValue: api }] });
        return { store: TestBed.inject(NeatStore), api };
    }

    const status = (code: number) => vi.fn(() => throwError(() => new HttpErrorResponse({ status: code })));

    it('takes the kcal of today from the server, with the ones of deleted activities', async () => {
        const { store } = setup({ getTemplates: vi.fn(() => of({ caloriesToday: 640, templates: [protocol] })) });

        expect(await store.loadTemplates()).toBe(true);

        expect(store.templatesLoaded()).toBe(true);
        expect(store.caloriesToday()).toBe(640);
    });

    it('reads today again from the server after +1 and -1', async () => {
        const { store, api } = setup();

        await store.addOne('t-1');
        await store.removeOne('t-1');

        expect(api.addOne).toHaveBeenCalledWith('t-1');
        expect(api.removeOne).toHaveBeenCalledWith('t-1');
        expect(api.getTemplates).toHaveBeenCalledTimes(2);
        // Nobody asked for the history
        expect(api.getHistory).not.toHaveBeenCalled();
    });

    it('refreshes the history after +1 and -1 only when it is on screen', async () => {
        const { store, api } = setup();
        await store.addOne('t-1', true);
        await store.removeOne('t-1', true);
        expect(api.getHistory).toHaveBeenCalledTimes(2);

        // Back in the home: it was loaded before, but nobody shows it
        await store.addOne('t-1');

        expect(api.getHistory).toHaveBeenCalledTimes(2);
    });

    it('ignores a second tap while the first one is being saved', async () => {
        const answer = new Subject<{ timesToday: number }>();
        const { store, api } = setup({ addOne: vi.fn(() => answer) });

        const first = store.addOne('t-1');
        await store.addOne('t-1');
        expect(store.busyId()).toBe('t-1');
        answer.next({ timesToday: 2 });
        answer.complete();
        await first;

        expect(api.addOne).toHaveBeenCalledTimes(1);
        expect(store.busyId()).toBeNull();
    });

    it('explains that a repeated name is not allowed', async () => {
        const { store } = setup({ createTemplate: status(409) });

        expect(await store.saveTemplate(null, request)).toBe(false);

        expect(store.error()).toBe('Ya tienes una actividad con ese nombre');
    });

    it('creates or updates depending on the id', async () => {
        const { store, api } = setup();

        expect(await store.saveTemplate(null, request)).toBe(true);
        expect(await store.saveTemplate('t-1', request)).toBe(true);

        expect(api.createTemplate).toHaveBeenCalledExactlyOnceWith(request);
        expect(api.updateTemplate).toHaveBeenCalledExactlyOnceWith('t-1', request);
    });

    it('explains that a day cannot have the same activity twice', async () => {
        const { store } = setup({ correct: status(409) });

        expect(await store.correct('l-1', { date: '2026-12-23', times: 1, caloriesPerTime: 40 })).toBe(false);

        expect(store.error()).toBe('Ya tienes esa actividad apuntada ese día: corrige aquel registro');
    });

    it('reloads today and the history after correcting or deleting an entry', async () => {
        const { store, api } = setup();

        await store.correct('l-1', { date: '2026-12-23', times: 1, caloriesPerTime: 40 });
        await store.deleteEntry('l-1');

        expect(api.getHistory).toHaveBeenCalledTimes(2);
        expect(api.getTemplates).toHaveBeenCalledTimes(2);
    });

    it('keeps the error of the activities when the history loads well', async () => {
        const { store } = setup({ getTemplates: status(500) });

        expect(await store.correct('l-1', { date: '2026-12-23', times: 1, caloriesPerTime: 40 })).toBe(false);

        expect(store.history()).toEqual([entry]);
        expect(store.error()).toBe('No se han podido cargar tus actividades');
    });

    it('is saving until everything is read again, and ignores a second save meanwhile', async () => {
        const templates = new Subject<{ caloriesToday: number; templates: ActivityTemplate[] }>();
        const { store, api } = setup({ getTemplates: vi.fn(() => templates) });

        const first = store.deleteEntry('l-1');
        await vi.waitFor(() => expect(api.getTemplates).toHaveBeenCalled());
        expect(store.saving()).toBe(true);
        expect(await store.deleteEntry('l-1')).toBe(false);
        templates.next({ caloriesToday: 0, templates: [] });
        templates.complete();

        expect(await first).toBe(true);
        expect(api.deleteEntry).toHaveBeenCalledTimes(1);
        expect(store.saving()).toBe(false);
    });
});
