import { HttpErrorResponse } from '@angular/common/http';
import { TestBed } from '@angular/core/testing';
import { of, throwError } from 'rxjs';
import { vi } from 'vitest';
import {
    BodyFatApiService,
    BodyFatEntry,
    BodyFatEstimationQuota,
    EstimateBodyFatFromPhotosResult,
} from '../data/body-fat-api.service';
import { BodyFatStore } from './body-fat.store';

describe('BodyFatStore', () => {
    const sampleEntry: BodyFatEntry = {
        id: 'bf-1',
        measuredAt: '2026-12-23T08:00:00Z',
        percentage: 15.2,
        source: 'PhotoAi',
        minPercentage: 13.5,
        maxPercentage: 17.0,
        reliabilityScore: 76,
        notes: 'En el anterior registro el espejo era diferente',
    };

    const sampleQuota: BodyFatEstimationQuota = {
        isEnabled: true,
        monthlyLimit: 2,
        usedThisMonth: 0,
        remainingThisMonth: 2,
        globalQuotaAvailable: true,
        resetsAtUtc: '2027-01-01T00:00:00Z',
    };

    function setup(overrides: Partial<Record<keyof BodyFatApiService, unknown>> = {}) {
        const apiMock = {
            getHistory: vi.fn(() => of([sampleEntry])),
            register: vi.fn(() => of({ id: 'bf-2' })),
            correct: vi.fn(() => of(void 0)),
            delete: vi.fn(() => of(void 0)),
            getQuota: vi.fn(() => of(sampleQuota)),
            estimateFromPhotos: vi.fn(() =>
                of<EstimateBodyFatFromPhotosResult>({
                    estimable: true,
                    estimatedPercentage: 15.2,
                    minPercentage: 13.5,
                    maxPercentage: 17.0,
                    reliabilityScore: 76,
                    explanation: 'Definición abdominal visible',
                    comparisonNotes: 'En el anterior registro el espejo era diferente',
                    qualityIssues: [],
                    rejectionReason: null,
                    remainingThisMonth: 1,
                })
            ),
            ...overrides,
        };

        TestBed.configureTestingModule({
            providers: [
                BodyFatStore,
                { provide: BodyFatApiService, useValue: apiMock },
            ],
        });

        return { store: TestBed.inject(BodyFatStore), apiMock };
    }

    it('loads body fat history and marks loaded', async () => {
        const { store } = setup();
        const ok = await store.loadHistory();

        expect(ok).toBe(true);
        expect(store.loaded()).toBe(true);
        expect(store.history()).toEqual([sampleEntry]);
    });

    it('updates remaining monthly quota after an AI estimation', async () => {
        const { store } = setup();
        await store.loadQuota();
        expect(store.quota()?.remainingThisMonth).toBe(2);

        const result = await store.estimateFromPhotos({
            sex: 'Male',
            checkInDate: '2026-12-23',
            currentPhotos: { front: new Blob([new Uint8Array(10)], { type: 'image/jpeg' }) },
        });

        expect(result?.estimable).toBe(true);
        expect(result?.reliabilityScore).toBe(76);
        expect(store.quota()?.remainingThisMonth).toBe(1);
        expect(store.quota()?.usedThisMonth).toBe(1);
    });

    it('surfaces server quota errors cleanly on 429', async () => {
        const { store } = setup({
            estimateFromPhotos: vi.fn(() =>
                throwError(
                    () =>
                        new HttpErrorResponse({
                            status: 429,
                            error: { detail: 'Has alcanzado tu límite de estimaciones con IA de este mes' },
                        })
                )
            ),
        });

        const result = await store.estimateFromPhotos({
            sex: 'Male',
            checkInDate: '2026-12-23',
            currentPhotos: { front: new Blob([new Uint8Array(10)], { type: 'image/jpeg' }) },
        });

        expect(result).toBeNull();
        expect(store.estimationError()).toBe('Has alcanzado tu límite de estimaciones con IA de este mes');
    });

    it('registers a measurement and refreshes history', async () => {
        const { store, apiMock } = setup();
        const ok = await store.register({
            measuredAt: '2026-12-23T08:00:00Z',
            percentage: 15.2,
            source: 'PhotoAi',
            minPercentage: 13.5,
            maxPercentage: 17.0,
            reliabilityScore: 76,
            notes: 'Ok',
        });

        expect(ok).toBe(true);
        expect(apiMock.register).toHaveBeenCalledTimes(1);
        expect(apiMock.getHistory).toHaveBeenCalledTimes(1);
    });
});
