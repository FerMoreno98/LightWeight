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

    async function render(templates: ActivityTemplate[], manage = false) {
        const api = {
            getTemplates: vi.fn(() => of({ caloriesToday: 0, templates })),
            getHistory: vi.fn(() => of([])),
            addOne: vi.fn(() => of({ timesToday: 1 })),
            removeOne: vi.fn(),
        };
        TestBed.configureTestingModule({ imports: [ActivityCard], providers: [provideRouter([]), { provide: NeatApiService, useValue: api }] });
        const fixture = TestBed.createComponent(ActivityCard);
        fixture.componentRef.setInput('manage', manage);
        await fixture.whenStable();
        fixture.detectChanges();
        const el = fixture.nativeElement as HTMLElement;
        return { el, api, fixture, button: (label: string) => el.querySelector<HTMLButtonElement>(`button[aria-label="${label}"]`)! };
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

    it('does not go over the maximum of a day', async () => {
        const { button } = await render([template({ timesToday: 99 }), template({ id: 't-2', name: 'Fútbol', timesToday: 100 })]);

        expect(button('Sumar una vez: Protocolo').disabled).toBe(false);
        expect(button('Sumar una vez: Fútbol').disabled).toBe(true);
    });

    it.each([[true, 1], [false, 0]])('with manage %s, +1 reads the history %i times', async (manage, times) => {
        const { api, fixture, button } = await render([template({})], manage);

        button('Sumar una vez: Protocolo').click();
        await fixture.whenStable();

        expect(api.getTemplates).toHaveBeenCalledTimes(2);
        expect(api.getHistory).toHaveBeenCalledTimes(times);
    });

    it('invites to create the first activity', async () => {
        const { el } = await render([]);

        expect(el.querySelector('a[href="/activity"]')?.textContent).toContain('Crear');
    });
});
