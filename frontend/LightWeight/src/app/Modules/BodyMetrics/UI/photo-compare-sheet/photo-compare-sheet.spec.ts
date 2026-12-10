import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { EvolutionPoint } from '../../../Dashboard/data/dashboard-api.service';
import { PhotoCheckInDto } from '../../data/progress-photos-api.service';
import { ProgressPhotosStore } from '../../state/progress-photos.store';
import { findNearestWaist } from '../photos-panel/photo-utils';
import { PhotoCompareSheet } from './photo-compare-sheet';

class MockComparatorStore {
    sessions = signal<PhotoCheckInDto[]>([]);
    allCheckIns = signal<PhotoCheckInDto[]>([]);
    loadingCheckIns = signal(false);
    perimeters = signal<EvolutionPoint[]>([]);

    loadComparatorData = vi.fn(async () => undefined);
    peekPhotoUrl = vi.fn(() => null);
    getPhotoUrl = vi.fn(async (id: string, variant: string) => `blob:${id}:${variant}`);
}

const sampleCheckIns: PhotoCheckInDto[] = [
    {
        date: '2026-12-10',
        nearestWeight: { weight: 76.3, measuredAt: '2026-12-10T08:00:00Z', isExactDay: true },
        photos: [
            {
                id: 'p-new-front',
                takenAt: '2026-12-10T12:00:00Z',
                pose: 'front',
                thumbSize: 200,
                viewSize: 1200,
                uploadedAt: '2026-12-10T12:00:00Z',
            },
        ],
    },
    {
        date: '2026-11-01',
        nearestWeight: { weight: 78.4, measuredAt: '2026-11-01T08:00:00Z', isExactDay: true },
        photos: [
            {
                id: 'p-old-front',
                takenAt: '2026-11-01T12:00:00Z',
                pose: 'front',
                thumbSize: 200,
                viewSize: 1200,
                uploadedAt: '2026-11-01T12:00:00Z',
            },
        ],
    },
];

const samplePerimeters: EvolutionPoint[] = [
    { measuredAt: '2026-11-02T09:00:00Z', waist: 84.5, chest: 100 },
    { measuredAt: '2026-12-10T09:00:00Z', waist: 81.5, chest: 99 },
];

describe('PhotoCompareSheet', () => {
    let fixture: ComponentFixture<PhotoCompareSheet>;
    let component: PhotoCompareSheet;
    let store: MockComparatorStore;

    beforeEach(async () => {
        store = new MockComparatorStore();
        store.allCheckIns.set(sampleCheckIns);
        store.perimeters.set(samplePerimeters);

        await TestBed.configureTestingModule({
            imports: [PhotoCompareSheet],
            providers: [{ provide: ProgressPhotosStore, useValue: store }],
        }).compileComponents();

        fixture = TestBed.createComponent(PhotoCompareSheet);
        component = fixture.componentInstance;
    });

    it('orders the older photo on the left, decrypts both views and renders weight, waist and delta chips', async () => {
        // Deliberately pass newer photo first to verify automatic chronological ordering
        fixture.componentRef.setInput('initialLeftId', 'p-new-front');
        fixture.componentRef.setInput('initialRightId', 'p-old-front');
        fixture.componentRef.setInput('open', true);
        fixture.detectChanges();
        await new Promise((r) => setTimeout(r));
        fixture.detectChanges();

        expect(store.loadComparatorData).toHaveBeenCalledTimes(1);
        expect(component.leftId()).toBe('p-old-front');
        expect(component.rightId()).toBe('p-new-front');
        expect(store.getPhotoUrl).toHaveBeenCalledWith('p-old-front', 'view');
        expect(store.getPhotoUrl).toHaveBeenCalledWith('p-new-front', 'view');

        const text = fixture.nativeElement.textContent as string;
        expect(text).toContain('39 días');
        expect(text).toContain('Peso −2,1 kg');
        expect(text).toContain('Cintura −3,0 cm');
        expect(text).toContain('78,4 kg');
        expect(text).toContain('76,3 kg');
        expect(text).toContain('Cintura 84,5 cm');
        expect(text).toContain('Cintura 81,5 cm');

        // Swapping sides flips left and right
        component.swapSides();
        fixture.detectChanges();
        expect(component.leftId()).toBe('p-new-front');
        expect(component.rightId()).toBe('p-old-front');
    });

    it('matches nearest waist within ±7 days and ignores measurements outside the window or with null waist', () => {
        const points: EvolutionPoint[] = [
            { measuredAt: '2026-10-01T08:00:00Z', waist: 90 },
            { measuredAt: '2026-11-08T08:00:00Z', waist: null },
            { measuredAt: '2026-11-12T08:00:00Z', waist: 83.2 },
            { measuredAt: '2026-11-10T08:00:00Z', waist: 82.8 },
        ];

        // Exact day match wins
        expect(findNearestWaist('2026-11-10', points)).toEqual({
            waist: 82.8,
            measuredAt: '2026-11-10T08:00:00Z',
            isExactDay: true,
        });

        // 2 days away within ±7 window
        expect(findNearestWaist('2026-11-14', points)).toEqual({
            waist: 83.2,
            measuredAt: '2026-11-12T08:00:00Z',
            isExactDay: false,
        });

        // Outside ±7 window -> null
        expect(findNearestWaist('2026-12-20', points)).toBeNull();
    });
});
