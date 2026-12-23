import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import {
    EstimateBodyFatFromPhotosResult,
    SaveBodyFatRequest,
} from '../../data/body-fat-api.service';
import { AI_PHOTO_PREPARER, PreparedAiPhoto } from '../../data/photo-quality';
import { PhotoCheckInDto, PhotoItemDto, PhotoPose } from '../../data/progress-photos-api.service';
import { BodyFatStore } from '../../state/body-fat.store';
import { ProgressPhotosStore } from '../../state/progress-photos.store';
import { UserProfileStore } from '../../../UserProfile/state/user-profile.store';
import { buildTakenAtUtc, formatCheckInDate, PHOTO_POSES, poseLabel } from '../photos-panel/photo-utils';

export interface CheckedPosePhoto {
    pose: PhotoPose;
    photo: PhotoItemDto;
    prepared: PreparedAiPhoto;
}

const numFormatter = new Intl.NumberFormat('es-ES', { maximumFractionDigits: 1 });

@Component({
    selector: 'app-photo-bodyfat-sheet',
    standalone: true,
    imports: [FormsModule, RouterLink],
    templateUrl: './photo-bodyfat-sheet.html',
    host: {
        '(document:keydown.escape)': 'onEscape()',
    },
})
export class PhotoBodyFatSheet {
    protected readonly bodyFatStore = inject(BodyFatStore);
    protected readonly photosStore = inject(ProgressPhotosStore);
    protected readonly profileStore = inject(UserProfileStore);
    private readonly preparePhoto = inject(AI_PHOTO_PREPARER);

    protected readonly formatCheckInDate = formatCheckInDate;
    protected readonly poseLabel = poseLabel;

    /** Selected check-in to estimate (null = sheet closed) */
    session = input<PhotoCheckInDto | null>(null);
    /** Immediately older check-in to optionally include for relative delta & environment comparison */
    previousSession = input<PhotoCheckInDto | null>(null);
    closed = output<void>();

    // Local preparation & quality check state
    preparing = signal(false);
    prepareError = signal<string | null>(null);
    checkedPhotos = signal<CheckedPosePhoto[]>([]);
    includePrevious = signal(true);
    consentModalOpen = signal(false);

    // Estimation result & editable save form
    result = signal<EstimateBodyFatFromPhotosResult | null>(null);
    editablePercentage = signal<number | null>(null);
    editableNotes = signal('');
    savedNotice = signal(false);

    private runVersion = 0;

    readonly hasBlockers = computed(() =>
        this.checkedPhotos().some((p) => p.prepared.blockers.length > 0)
    );

    readonly missingPoses = computed(() => {
        const present = new Set(this.checkedPhotos().map((p) => p.pose));
        return PHOTO_POSES.filter((p) => !present.has(p.key));
    });

    readonly previousBodyFatAnchor = computed<number | null>(() => {
        const prev = this.previousSession();
        if (!prev) return null;
        const prevMs = Date.parse(`${prev.date}T12:00:00Z`);
        // Prefer a body fat measurement within 14 days of the previous check-in
        const candidates = this.bodyFatStore
            .history()
            .filter((entry) => Math.abs(Date.parse(entry.measuredAt) - prevMs) <= 14 * 24 * 60 * 60 * 1000)
            .sort((a, b) => Math.abs(Date.parse(a.measuredAt) - prevMs) - Math.abs(Date.parse(b.measuredAt) - prevMs));
        return candidates[0]?.percentage ?? null;
    });

    readonly photosToShareCount = computed(() => {
        const currentCount = this.checkedPhotos().length;
        const prev = this.includePrevious() ? this.previousSession() : null;
        if (!prev) return currentCount;
        const prevUniquePoses = new Set(prev.photos.map((p) => p.pose)).size;
        return currentCount + prevUniquePoses;
    });

    readonly canRequestEstimate = computed(() => {
        const quota = this.bodyFatStore.quota();
        const profile = this.profileStore.profile();
        return (
            !this.preparing() &&
            !this.bodyFatStore.estimating() &&
            this.checkedPhotos().length > 0 &&
            !this.hasBlockers() &&
            profile !== null &&
            quota !== null &&
            quota.isEnabled &&
            quota.globalQuotaAvailable &&
            quota.remainingThisMonth > 0
        );
    });

    constructor() {
        effect(() => {
            const current = this.session();
            if (!current) {
                this.resetState();
                return;
            }
            void this.initializeForSession(current);
        });
    }

    formatPercent(value: number | null): string {
        return value === null ? '—' : `${numFormatter.format(value)} %`;
    }

    reliabilityBadgeClass(score: number): string {
        if (score >= 80) return 'border-accent/35 bg-accent/12 text-accent';
        if (score >= 55) return 'border-warning/35 bg-warning/12 text-warning';
        return 'border-danger/35 bg-danger/12 text-danger';
    }

    reliabilityBarClass(score: number): string {
        if (score >= 80) return 'bg-accent';
        if (score >= 55) return 'bg-warning';
        return 'bg-danger';
    }

    reliabilityLabel(score: number): string {
        if (score >= 80) return 'Alta';
        if (score >= 55) return 'Media';
        return 'Baja';
    }

    openConsentModal(): void {
        if (!this.canRequestEstimate()) return;
        this.bodyFatStore.clearEstimationError();
        this.consentModalOpen.set(true);
    }

    closeConsentModal(): void {
        if (this.bodyFatStore.estimating()) return;
        this.consentModalOpen.set(false);
    }

    async confirmAndRunEstimation(): Promise<void> {
        this.consentModalOpen.set(false);
        await this.runEstimation();
    }

    async runEstimation(): Promise<void> {
        const current = this.session();
        const profile = this.profileStore.profile();
        if (!current || !profile || !this.canRequestEstimate()) return;

        this.bodyFatStore.clearEstimationError();
        this.prepareError.set(null);

        const currentPhotos: Partial<Record<PhotoPose, Blob>> = {};
        for (const item of this.checkedPhotos()) {
            currentPhotos[item.pose] = item.prepared.blob;
        }

        let previousPhotos: Partial<Record<PhotoPose, Blob>> | null = null;
        const prev = this.includePrevious() ? this.previousSession() : null;
        if (prev) {
            try {
                previousPhotos = await this.preparePreviousPhotos(prev);
            } catch {
                // Non-critical: fall back to current check-in only if previous photos fail to decrypt
                previousPhotos = null;
            }
        }

        const estimation = await this.bodyFatStore.estimateFromPhotos({
            sex: profile.sex,
            checkInDate: current.date,
            currentPhotos,
            previousCheckInDate: prev?.date ?? null,
            previousPercentage: prev ? this.previousBodyFatAnchor() : null,
            previousPhotos,
        });

        if (!estimation) return;

        this.result.set(estimation);
        if (estimation.estimable && estimation.estimatedPercentage !== null) {
            this.editablePercentage.set(estimation.estimatedPercentage);
            this.editableNotes.set(combineAiNotes(estimation.explanation, estimation.comparisonNotes));
        }
    }

    async saveEstimate(): Promise<void> {
        const current = this.session();
        const est = this.result();
        const pct = this.editablePercentage();
        if (!current || !est || !est.estimable || pct === null || !Number.isFinite(pct)) return;

        // Keep range consistent if the user nudged the estimated value manually
        let min = est.minPercentage;
        let max = est.maxPercentage;
        if (min !== null && max !== null && (min > pct || pct > max)) {
            min = null;
            max = null;
        }

        const trimmedNotes = this.editableNotes().trim().slice(0, 800);
        const payload: SaveBodyFatRequest = {
            measuredAt: buildTakenAtUtc(current.date),
            percentage: pct,
            source: 'PhotoAi',
            minPercentage: min,
            maxPercentage: max,
            reliabilityScore: est.reliabilityScore,
            notes: trimmedNotes.length > 0 ? trimmedNotes : null,
        };

        const ok = await this.bodyFatStore.register(payload);
        if (ok) {
            this.savedNotice.set(true);
        }
    }

    close(): void {
        if (this.bodyFatStore.estimating() || this.bodyFatStore.saving()) return;
        this.closed.emit();
    }

    onEscape(): void {
        if (this.consentModalOpen()) {
            this.closeConsentModal();
            return;
        }
        if (this.session()) {
            this.close();
        }
    }

    private async initializeForSession(current: PhotoCheckInDto): Promise<void> {
        const version = ++this.runVersion;
        this.resetState();
        this.includePrevious.set(this.previousSession() !== null);
        this.preparing.set(true);

        try {
            await Promise.all([
                this.profileStore.ensureLoaded(),
                this.bodyFatStore.loadQuota(),
                this.bodyFatStore.loaded() ? Promise.resolve(true) : this.bodyFatStore.loadHistory(),
            ]);

            const picked = pickLatestPhotoPerPose(current.photos);
            const checked: CheckedPosePhoto[] = [];

            for (const photo of picked) {
                const decrypted = await this.photosStore.getDecryptedPhotoBlob(photo.id, 'view');
                const prepared = await this.preparePhoto(decrypted);
                if (version !== this.runVersion) return;
                checked.push({ pose: photo.pose, photo, prepared });
            }

            if (version === this.runVersion) {
                this.checkedPhotos.set(checked);
            }
        } catch {
            if (version === this.runVersion) {
                this.prepareError.set('No se han podido preparar las fotos descifradas para el análisis local.');
            }
        } finally {
            if (version === this.runVersion) {
                this.preparing.set(false);
            }
        }
    }

    private async preparePreviousPhotos(prev: PhotoCheckInDto): Promise<Partial<Record<PhotoPose, Blob>>> {
        const picked = pickLatestPhotoPerPose(prev.photos);
        const result: Partial<Record<PhotoPose, Blob>> = {};
        for (const photo of picked) {
            const decrypted = await this.photosStore.getDecryptedPhotoBlob(photo.id, 'view');
            const prepared = await this.preparePhoto(decrypted);
            result[photo.pose] = prepared.blob;
        }
        return result;
    }

    private resetState(): void {
        this.preparing.set(false);
        this.prepareError.set(null);
        this.checkedPhotos.set([]);
        this.consentModalOpen.set(false);
        this.result.set(null);
        this.editablePercentage.set(null);
        this.editableNotes.set('');
        this.savedNotice.set(false);
        this.bodyFatStore.clearEstimationError();
        this.bodyFatStore.clearError();
    }
}

function pickLatestPhotoPerPose(photos: readonly PhotoItemDto[]): PhotoItemDto[] {
    const byPose = new Map<PhotoPose, PhotoItemDto>();
    for (const photo of photos) {
        const existing = byPose.get(photo.pose);
        if (!existing || photo.uploadedAt > existing.uploadedAt) {
            byPose.set(photo.pose, photo);
        }
    }
    return PHOTO_POSES.map((p) => byPose.get(p.key)).filter((p): p is PhotoItemDto => p !== undefined);
}

function combineAiNotes(explanation: string | null, comparisonNotes: string | null): string {
    const parts: string[] = [];
    if (explanation?.trim()) parts.push(explanation.trim());
    if (comparisonNotes?.trim()) parts.push(`Comparación: ${comparisonNotes.trim()}`);
    return parts.join('\n').slice(0, 800);
}
