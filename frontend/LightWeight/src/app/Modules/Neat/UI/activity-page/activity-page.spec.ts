import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import { NeatApiService } from '../../data/neat-api.service';
import { NeatStore } from '../../state/neat.store';
import { ActivityPage } from './activity-page';

describe('ActivityPage', () => {
    async function render() {
        const api = {
            getTemplates: vi.fn(() => of({ caloriesToday: 0, templates: [] })),
            getHistory: vi.fn(() => of([])),
            createTemplate: vi.fn(() => of({ id: 't-1' })),
            correct: vi.fn(() => throwError(() => new HttpErrorResponse({ status: 409 }))),
        };
        TestBed.configureTestingModule({ imports: [ActivityPage], providers: [provideRouter([]), { provide: NeatApiService, useValue: api }] });
        const fixture = TestBed.createComponent(ActivityPage);
        await fixture.whenStable();
        const el = fixture.nativeElement as HTMLElement;
        const alerts = () => {
            fixture.detectChanges();
            return [...el.querySelectorAll('[role="alert"]')].map(a => a.textContent?.trim());
        };
        return { page: fixture.componentInstance, api, el, alerts };
    }

    it('shows the error of the form inside it, without hiding the one of the history', async () => {
        const { page, el, alerts } = await render();

        await page.saveTemplate();
        await TestBed.inject(NeatStore).correct('l-1', { date: '2026-12-23', times: 1, caloriesPerTime: 40 });

        expect(alerts()).toEqual(['Ya tienes esa actividad apuntada ese día: corrige aquel registro', 'Ponle un nombre']);
        expect(el.querySelector('form [role="alert"]')?.textContent).toContain('Ponle un nombre');
    });

    it.each([0, 1441, 2.5])('says the limits of the minutes with %d', async minutes => {
        const { page, api } = await render();
        page.name.set('Paseo');
        page.calories.set(100);
        page.minutes.set(minutes);

        await page.saveTemplate();

        expect(page.formError()).toMatch(/entre 1 y 1\.?440$/);
        expect(api.createTemplate).not.toHaveBeenCalled();
    });
});
