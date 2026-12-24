import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ActivityTemplate, NeatApiService } from '../../data/neat-api.service';
import { ActivityCard } from './activity-card';

describe('ActivityCard', () => {
    const template = (over: Partial<ActivityTemplate>): ActivityTemplate => ({
        id: 't-1', name: 'Protocolo', caloriesPerTime: 40, minutesPerTime: null, description: null, timesToday: 0, caloriesToday: 0, ...over,
    });

    async function render(templates: ActivityTemplate[]) {
        const api = { getTemplates: vi.fn(() => of(templates)), addOne: vi.fn(() => of({ timesToday: 1 })), removeOne: vi.fn() };
        TestBed.configureTestingModule({ imports: [ActivityCard], providers: [provideRouter([]), { provide: NeatApiService, useValue: api }] });
        const fixture = TestBed.createComponent(ActivityCard);
        await fixture.whenStable();
        fixture.detectChanges();
        const el = fixture.nativeElement as HTMLElement;
        return { el, api, button: (label: string) => el.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)! };
    }

    it('logs one time with a single tap, without asking for anything', async () => {
        const { api, button } = await render([template({})]);

        button('Sumar una vez: Protocolo').click();

        expect(api.addOne).toHaveBeenCalledExactlyOnceWith('t-1');
    });

    it('only allows taking one back when there is some today', async () => {
        const { button } = await render([template({}), template({ id: 't-2', name: 'Fútbol', timesToday: 1, caloriesToday: 600 })]);

        expect(button('Quitar una vez: Protocolo').disabled).toBe(true);
        expect(button('Quitar una vez: Fútbol').disabled).toBe(false);
    });

    it('invites to create the first activity', async () => {
        const { el } = await render([]);

        expect(el.querySelector('a[href="/activity"]')?.textContent).toContain('Crear');
    });
});
