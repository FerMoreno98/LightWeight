import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { of } from 'rxjs';
import { DashboardApiService, ExerciseSummary } from '../../data/dashboard-api.service';
import { TrainingApiService } from '../../../Training/data/training-api.service';
import { ProgressList } from './progress-list';

const NOW = '2026-12-09T17:54:00Z';

const sampleExercises: ExerciseSummary[] = [
  { exerciseId: 'e1', name: 'Crunch en polea alta', lastPerformedAt: NOW, sessions: 3, lastEstimatedOneRepMax: 55.4, trend: 16.6 },
  { exerciseId: 'e2', name: 'Seal row con mancuernas', lastPerformedAt: NOW, sessions: 3, lastEstimatedOneRepMax: 16.9, trend: 12.7 },
  { exerciseId: 'e3', name: 'Leg curl sentado', lastPerformedAt: NOW, sessions: 2, lastEstimatedOneRepMax: 102.7, trend: 1.5 }, // stable within ±2 %
  { exerciseId: 'e4', name: 'Press inclinado con mancuernas', lastPerformedAt: NOW, sessions: 2, lastEstimatedOneRepMax: 35.8, trend: -8.2 },
  { exerciseId: 'e5', name: 'Sentadilla hack', lastPerformedAt: NOW, sessions: 1, lastEstimatedOneRepMax: 108.0, trend: null },
];

async function render(exercises: ExerciseSummary[], macrocycleId: string | null = 'm1', macroExercises: ExerciseSummary[] = exercises) {
  await TestBed.configureTestingModule({
    imports: [ProgressList],
    providers: [
      provideRouter([]),
      {
        provide: DashboardApiService,
        useValue: {
          GetTrainingLocations: () => of({ locations: [], hasUnassigned: true }),
          GetExercises: (_exMacro: string | null, marksMacro: string | null) => of(marksMacro ? macroExercises : exercises),
        },
      },
      { provide: TrainingApiService, useValue: { GetCurrentMicrocycle: () => of({ macrocycleId }) } },
    ],
  }).compileComponents();
  const fixture = TestBed.createComponent(ProgressList);
  await fixture.whenStable();
  await new Promise(resolve => setTimeout(resolve));
  await fixture.whenStable();
  return fixture;
}

describe('ProgressList', () => {
  it('groups exercises into up, stable (±2%) and watch list in Estado de tu fuerza', async () => {
    const fixture = await render(sampleExercises, null);
    const el = fixture.nativeElement as HTMLElement;

    expect(el.textContent).toContain('Estado de tu fuerza');
    expect(el.textContent).toContain('2 de 4 suben');
    expect(el.textContent).toContain('↑ 2 suben');
    expect(el.textContent).toContain('= 1 estable');
    expect(el.textContent).toContain('↓ 1 baja');
    expect(el.textContent).toContain('Mayores subidas');
    expect(el.textContent).toContain('A vigilar');

    const statusLinks = [...el.querySelectorAll<HTMLAnchorElement>('section[aria-label="Estado de tu fuerza"] a')];
    expect(statusLinks.map(a => a.getAttribute('href'))).toEqual(['/progress/e1', '/progress/e2', '/progress/e4']);
  });

  it('filters the exercise list with the unified trend segmented control', async () => {
    const fixture = await render(sampleExercises, null);
    const el = fixture.nativeElement as HTMLElement;
    const buttons = [...el.querySelectorAll<HTMLButtonElement>('[aria-label="Filtrar por tendencia"] button')];
    expect(buttons.map(b => b.textContent?.replace(/\s+/g, ' ').trim())).toEqual(['Todos 5', 'Suben 2', 'Vigilar 1', 'Sin dato 1']);

    buttons[2].click(); // Vigilar
    fixture.detectChanges();
    const watchItems = [...el.querySelectorAll<HTMLAnchorElement>('.mt-3.space-y-2 a')];
    expect(watchItems.map(a => a.getAttribute('href'))).toEqual(['/progress/e4']);

    buttons[3].click(); // Sin dato
    fixture.detectChanges();
    const uncomparedItems = [...el.querySelectorAll<HTMLAnchorElement>('.mt-3.space-y-2 a')];
    expect(uncomparedItems.map(a => a.getAttribute('href'))).toEqual(['/progress/e5']);
  });

  it('collapses the status card when no exercise has a comparison in the current macrocycle and lets the user switch marks to history', async () => {
    const firstWeekOnly: ExerciseSummary[] = [
      { exerciseId: 'e1', name: 'Crunch en polea alta', lastPerformedAt: NOW, sessions: 1, lastEstimatedOneRepMax: 55.4, trend: null },
    ];
    const fixture = await render(sampleExercises, 'm1', firstWeekOnly);
    const el = fixture.nativeElement as HTMLElement;

    expect(el.textContent).toContain('aparecerá cuando repitas un ejercicio');
    const switchBtn = [...el.querySelectorAll<HTMLButtonElement>('button')].find(b => b.textContent?.includes('Usar marcas del histórico'))!;
    switchBtn.click();
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();

    expect(el.textContent).toContain('2 de 4 suben');
  });
});
