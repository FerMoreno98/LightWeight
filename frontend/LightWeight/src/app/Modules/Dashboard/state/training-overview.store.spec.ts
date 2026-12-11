import { TestBed } from '@angular/core/testing';
import { of } from 'rxjs';
import { DashboardApiService, TrainingSessionSummary } from '../data/dashboard-api.service';
import { TrainingApiService } from '../../Training/data/training-api.service';
import { TrainingOverviewStore } from './training-overview.store';

function makeSessions(count: number): TrainingSessionSummary[] {
  return Array.from({ length: count }, (_, i) => ({
    sessionId: `s${i + 1}`,
    name: `Sesión ${i + 1}`,
    weekNumber: Math.floor(i / 3) + 1,
    startedAt: new Date(Date.UTC(2026, 9, 1 + i, 17, 30)).toISOString(),
    totalSets: 12,
    averageRpe: 8.5,
    motivation: 8,
    sleep: 7,
    doms: 3,
    nutrition: null,
  }));
}

function setup(macrocycleId: string | null, historyCount = 15) {
  const requested: (string | null)[] = [];
  const history = makeSessions(historyCount);
  const macro = makeSessions(2);
  TestBed.configureTestingModule({
    providers: [
      {
        provide: DashboardApiService,
        useValue: {
          GetTrainingVolume: () => of([]),
          GetTrainingSessions: (id: string | null = null) => {
            requested.push(id);
            return of(id ? macro : history);
          },
        },
      },
      { provide: TrainingApiService, useValue: { GetCurrentMicrocycle: () => of({ macrocycleId }) } },
    ],
  });
  return { store: TestBed.inject(TrainingOverviewStore), requested };
}

describe('TrainingOverviewStore', () => {
  it('loads the last 12 sessions by default, switches to 24 without refetching, and fetches macrocycle on demand', async () => {
    const { store, requested } = setup('m1', 15);

    await store.Load();
    expect(requested).toEqual([null]);
    expect(store.period()).toBe('12');
    expect(store.visibleSessions().length).toBe(12);
    expect(store.visibleSessions()[0].sessionId).toBe('s4');

    await store.SetPeriod('24');
    expect(requested).toEqual([null]);
    expect(store.visibleSessions().length).toBe(15);

    await store.SetPeriod('macrocycle');
    expect(requested).toEqual([null, 'm1']);
    expect(store.visibleSessions().length).toBe(2);
  });

  it('without an active macrocycle it stays on recent history even if macrocycle is requested', async () => {
    const { store, requested } = setup(null, 5);

    await store.Load();
    await store.SetPeriod('macrocycle');

    expect(store.hasMacrocycle()).toBe(false);
    expect(store.period()).toBe('12');
    expect(requested).toEqual([null]);
  });
});
