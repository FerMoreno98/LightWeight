import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NearestWeightDto, PhotoCheckInDto, PhotoItemDto, PhotoPose } from '../../data/progress-photos-api.service';
import { ProgressPhotosStore } from '../../state/progress-photos.store';
import {
    daysBetweenYmd,
    findNearestWaist,
    formatCheckInDate,
    formatElapsedDays,
    formatShortUtcDay,
    formatSignedDelta,
    formatWaistCm,
    formatWeightKg,
    NearestWaist,
    poseLabel,
} from '../photos-panel/photo-utils';

export interface ComparePhotoOption {
    photo: PhotoItemDto;
    date: string;
    nearestWeight: NearestWeightDto | null;
    nearestWaist: NearestWaist | null;
    optionLabel: string;
}

/**
 * Side-by-side comparison sheet (Option A):
 * displays two decrypted full-view photos next to each other with nearest weight & waist chips,
 * computed deltas and selectors backed by the full check-in history.
 */
@Component({
    selector: 'app-photo-compare-sheet',
    standalone: true,
    imports: [FormsModule],
    templateUrl: './photo-compare-sheet.html',
    styleUrl: './photo-compare-sheet.css',
    host: {
        '(document:keydown.escape)': 'onEscape()',
    },
})
export class PhotoCompareSheet {
    protected readonly store = inject(ProgressPhotosStore);
    protected readonly poseLabel = poseLabel;
    protected readonly formatCheckInDate = formatCheckInDate;
    protected readonly formatShortUtcDay = formatShortUtcDay;
    protected readonly formatWeightKg = formatWeightKg;
    protected readonly formatWaistCm = formatWaistCm;

    open = input(false);
    initialLeftId = input<string | null>(null);
    initialRightId = input<string | null>(null);

    closed = output<void>();

    leftId = signal<string | null>(null);
    rightId = signal<string | null>(null);

    leftUrl = signal<string | null>(null);
    leftThumbFallback = signal<string | null>(null);
    leftLoading = signal(false);
    leftFailed = signal(false);

    rightUrl = signal<string | null>(null);
    rightThumbFallback = signal<string | null>(null);
    rightLoading = signal(false);
    rightFailed = signal(false);

    private leftSeq = 0;
    private rightSeq = 0;

    /** Full list of selectable photos across all check-ins (falls back to loaded gallery until full index arrives) */
    readonly options = computed<ComparePhotoOption[]>(() => {
        const source: readonly PhotoCheckInDto[] =
            this.store.allCheckIns().length > 0 ? this.store.allCheckIns() : this.store.sessions();
        const perimeters = this.store.perimeters();

        const list: ComparePhotoOption[] = [];
        for (const session of source) {
            const nearestWaist = findNearestWaist(session.date, perimeters);
            const shortDate = formatShortUtcDay(`${session.date}T12:00:00Z`);
            const year = session.date.slice(0, 4);

            for (const photo of session.photos) {
                list.push({
                    photo,
                    date: session.date,
                    nearestWeight: session.nearestWeight,
                    nearestWaist,
                    optionLabel: `${shortDate} ${year} · ${poseLabel(photo.pose)}`,
                });
            }
        }
        return list;
    });

    readonly leftOption = computed<ComparePhotoOption | null>(
        () => this.options().find((o) => o.photo.id === this.leftId()) ?? null
    );
    readonly rightOption = computed<ComparePhotoOption | null>(
        () => this.options().find((o) => o.photo.id === this.rightId()) ?? null
    );

    readonly elapsedLabel = computed<string | null>(() => {
        const left = this.leftOption();
        const right = this.rightOption();
        if (!left || !right) return null;
        return formatElapsedDays(daysBetweenYmd(left.date, right.date));
    });

    readonly weightDeltaLabel = computed<string | null>(() => {
        const leftW = this.leftOption()?.nearestWeight?.weight;
        const rightW = this.rightOption()?.nearestWeight?.weight;
        if (leftW === undefined || rightW === undefined) return null;
        return formatSignedDelta(rightW - leftW, 'kg');
    });

    readonly waistDeltaLabel = computed<string | null>(() => {
        const leftC = this.leftOption()?.nearestWaist?.waist;
        const rightC = this.rightOption()?.nearestWaist?.waist;
        if (leftC === undefined || rightC === undefined) return null;
        return formatSignedDelta(rightC - leftC, 'cm');
    });

    constructor() {
        // Initialize selections and fetch full check-in index + perimeters whenever the sheet opens
        effect(() => {
            if (!this.open()) {
                return;
            }
            void this.store.loadComparatorData();

            const opts = this.options();
            const preLeft = this.initialLeftId();
            const preRight = this.initialRightId();

            if (preLeft && preRight) {
                // Place the older photo on the left ("Antes") and the newer on the right ("Después")
                const optA = opts.find((o) => o.photo.id === preLeft);
                const optB = opts.find((o) => o.photo.id === preRight);
                if (optA && optB && optA.photo.takenAt > optB.photo.takenAt) {
                    this.leftId.set(preRight);
                    this.rightId.set(preLeft);
                } else {
                    this.leftId.set(preLeft);
                    this.rightId.set(preRight);
                }
                return;
            }

            const [defaultLeft, defaultRight] = pickDefaultPair(opts);
            this.leftId.set(defaultLeft);
            this.rightId.set(defaultRight);
        });

        // If full check-in index arrives after opening and a side was still empty, populate defaults
        effect(() => {
            if (!this.open()) return;
            const opts = this.options();
            if ((!this.leftId() || !this.rightId()) && opts.length >= 2) {
                const [defaultLeft, defaultRight] = pickDefaultPair(opts);
                if (!this.leftId()) this.leftId.set(defaultLeft);
                if (!this.rightId()) this.rightId.set(defaultRight);
            }
        });

        // Decrypt left full-view image whenever leftId changes
        effect(() => {
            if (!this.open()) return;
            this.loadSideImage(
                this.leftId(),
                () => ++this.leftSeq,
                () => this.leftSeq,
                this.leftUrl,
                this.leftThumbFallback,
                this.leftLoading,
                this.leftFailed
            );
        });

        // Decrypt right full-view image whenever rightId changes
        effect(() => {
            if (!this.open()) return;
            this.loadSideImage(
                this.rightId(),
                () => ++this.rightSeq,
                () => this.rightSeq,
                this.rightUrl,
                this.rightThumbFallback,
                this.rightLoading,
                this.rightFailed
            );
        });
    }

    swapSides(): void {
        const prevLeft = this.leftId();
        const prevRight = this.rightId();
        this.leftId.set(prevRight);
        this.rightId.set(prevLeft);
    }

    close(): void {
        this.closed.emit();
    }

    onEscape(): void {
        if (this.open()) {
            this.close();
        }
    }

    private loadSideImage(
        photoId: string | null,
        nextSeq: () => number,
        currentSeq: () => number,
        urlSignal: ReturnType<typeof signal<string | null>>,
        thumbSignal: ReturnType<typeof signal<string | null>>,
        loadingSignal: ReturnType<typeof signal<boolean>>,
        failedSignal: ReturnType<typeof signal<boolean>>
    ): void {
        failedSignal.set(false);
        if (!photoId) {
            urlSignal.set(null);
            thumbSignal.set(null);
            loadingSignal.set(false);
            return;
        }

        thumbSignal.set(this.store.peekPhotoUrl(photoId, 'thumb'));
        const cachedView = this.store.peekPhotoUrl(photoId, 'view');
        if (cachedView) {
            urlSignal.set(cachedView);
            loadingSignal.set(false);
            return;
        }

        urlSignal.set(null);
        loadingSignal.set(true);
        const seq = nextSeq();

        void this.store
            .getPhotoUrl(photoId, 'view')
            .then((url) => {
                if (seq === currentSeq()) {
                    urlSignal.set(url);
                }
            })
            .catch(() => {
                if (seq === currentSeq()) {
                    failedSignal.set(true);
                }
            })
            .finally(() => {
                if (seq === currentSeq()) {
                    loadingSignal.set(false);
                }
            });
    }
}

/**
 * Chooses a sensible default before/after pair when opening the comparator directly:
 * prefers the oldest and newest photo sharing the same pose, otherwise oldest and newest overall.
 */
function pickDefaultPair(options: readonly ComparePhotoOption[]): [string | null, string | null] {
    if (options.length < 2) {
        return [options[0]?.photo.id ?? null, null];
    }

    for (const pose of ['front', 'side', 'back'] as PhotoPose[]) {
        const ofPose = options.filter((o) => o.photo.pose === pose);
        if (ofPose.length >= 2) {
            // Options are newest-first, so last = oldest ("Antes"), first = newest ("Después")
            return [ofPose[ofPose.length - 1].photo.id, ofPose[0].photo.id];
        }
    }

    return [options[options.length - 1].photo.id, options[0].photo.id];
}
