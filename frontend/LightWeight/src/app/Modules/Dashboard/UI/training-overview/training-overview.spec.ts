import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { DashboardApiService, TrainingSessionSummary, WeeklyVolume } from '../../data/dashboard-api.service';
import { TrainingApiService } from '../../../Training/data/training-api.service';
import { TrainingOverview } from './training-overview';

const session: TrainingSessionSummary = {
  sessionId: 's1',
  name: 'Torso A',
  weekNumber: 1,
  startedAt: '2026-10-05T17:30:00Z',
  totalSets: 14,
  averageRpe: 8.5,
  motivation: 8,
  sleep: 7,
  doms: 3,
  nutrition: null,
};
const week: WeeklyVolume = { microcycleId: 'w1', weekNumber: 1, startedAt: '2026-10-05T17:30:00Z', setsByMuscle: { Chest: 10 } };

async function render(
  volume: WeeklyVolume[],
  history: TrainingSessionSummary[],
  macrocycleId: string | null = 'm1',
  macroSessions: TrainingSessionSummary[] = [],
) {
  await TestBed.configureTestingModule({
    imports: [TrainingOverview],
    providers: [
      {
        provide: DashboardApiService,
        useValue: {
          GetTrainingVolume: () => of(volume),
          GetTrainingSessions: (id: string | null = null) => of(id ? macroSessions : history),
        },
      },
      { provide: TrainingApiService, useValue: { GetCurrentMicrocycle: () => of({ macrocycleId }) } },
    ],
  }).compileComponents();
  const fixture = TestBed.createComponent(TrainingOverview);
  await fixture.whenStable();
  await new Promise(resolve => setTimeout(resolve));
  await fixture.whenStable();
  return fixture;
}

describe('TrainingOverview', () => {
  it('shows the last 12 sessions by default even when the active macrocycle has no sessions yet, and shows empty state when switching to it', async () => {
    const fixture = await render([week], [session], 'new', []);
    const el = fixture.nativeElement as HTMLElement;

    expect(el.textContent).toContain('Carga, esfuerzo y recuperación');
    expect(el.textContent).toContain('Torso A');
    expect(el.textContent).toContain('14 series totales');

    const macroBtn = [...el.querySelectorAll<HTMLButtonElement>('[aria-label="Periodo"] button')].find(b =>
      b.textContent?.includes('Macrociclo actual'),
    )!;
    macroBtn.click();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();

    expect(el.textContent).toContain('Todavía no has terminado ninguna sesión en este macrociclo');
    expect(el.textContent).toContain('Ver últimas 12');
  });

  it('offers the Nutrición tab only when some session has FatSecret data and renders dashes for missing days', async () => {
    const without = (await render([week], [session], null)).nativeElement as HTMLElement;
    expect(without.querySelector('[role=tablist]')).toBeNull();
    TestBed.resetTestingModule();

    const withDiary: TrainingSessionSummary = {
      ...session,
      sessionId: 's2',
      name: 'Pierna A',
      startedAt: '2026-10-07T17:30:00Z',
      nutrition: { previousDayCalories: 2305, previousDayCarbohydratePerKg: 3.4, sameDayCalories: 2247, proteinPerKgLast7Days: null },
    };
    const fixture = await render([week], [session, withDiary], null);
    const el = fixture.nativeElement as HTMLElement;

    const tabs = [...el.querySelectorAll<HTMLButtonElement>('[role=tab]')];
    expect(tabs.map(t => t.textContent?.trim())).toEqual(['Bienestar', 'Nutrición']);

    tabs[1].click();
    fixture.detectChanges();

    expect(el.textContent).toContain('Kcal ant.');
    expect(el.textContent).toContain('2305');
    expect(el.textContent).toContain('—');
    expect(el.textContent).not.toContain('Prot 7d');
    expect(el.textContent).toContain('Nutrición · FatSecret');
  });

  it('updates the selected session detail card when clicking another session in the heatmap', async () => {
    const second: TrainingSessionSummary = {
      ...session,
      sessionId: 's2',
      name: 'Pull pesado',
      weekNumber: 2,
      startedAt: '2026-10-08T17:30:00Z',
      totalSets: 18,
      averageRpe: 9.2,
      sleep: 5,
      doms: 6,
      motivation: 6,
    };
    const fixture = await render([week], [session, second], null);
    const el = fixture.nativeElement as HTMLElement;

    // Latest session selected by default
    expect(el.textContent).toContain('Pull pesado');
    expect(el.textContent).toContain('Sem 2');

    // Click first session's sleep cell
    const sleepCell = el.querySelector<HTMLButtonElement>('button[aria-label^="Sueño 7 de 10"]')!;
    sleepCell.click();
    fixture.detectChanges();

    expect(el.textContent).toContain('Torso A');
    expect(el.textContent).toContain('Sem 1');
  });

  it('says there is nothing yet only when no session was ever finished', async () => {
    const el = (await render([], [], 'm1', [])).nativeElement as HTMLElement;

    expect(el.textContent).toContain('Aún no hay sesiones terminadas');
    expect(el.querySelector('[aria-label="Periodo"]')).toBeNull();
  });
});
