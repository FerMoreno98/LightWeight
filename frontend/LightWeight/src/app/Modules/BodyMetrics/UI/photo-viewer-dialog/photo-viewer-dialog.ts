import { Component, computed, effect, inject, input, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ConfirmDialog } from '../../../../Shared/confirm-dialog/confirm-dialog';
import { NearestWeightDto, PhotoItemDto, PhotoPose } from '../../data/progress-photos-api.service';
import { ProgressPhotosStore } from '../../state/progress-photos.store';
import {
    formatCheckInDate,
    formatShortUtcDay,
    formatWeightKg,
    isoToUtcYmd,
    PHOTO_POSES,
    poseLabel,
    todayLocalYmd,
} from '../photos-panel/photo-utils';

/**
 * Full-size decrypted photo viewer modal (`view` variant, 1600 px max) with inline
 * date/pose correction and confirmed deletion.
 */
@Component({
    selector: 'app-photo-viewer-dialog',
    standalone: true,
    imports: [FormsModule, ConfirmDialog],
    templateUrl: './photo-viewer-dialog.html',
    styleUrl: './photo-viewer-dialog.css',
    host: {
        '(document:keydown.escape)': 'onEscape()',
    },
})
export class PhotoViewerDialog {
    protected readonly store = inject(ProgressPhotosStore);
    protected readonly poses = PHOTO_POSES;
    protected readonly poseLabel = poseLabel;
    protected readonly formatCheckInDate = formatCheckInDate;
    protected readonly formatShortUtcDay = formatShortUtcDay;
    protected readonly formatWeightKg = formatWeightKg;
    protected readonly isoToUtcYmd = isoToUtcYmd;

    photo = input<PhotoItemDto | null>(null);
    nearestWeight = input<NearestWeightDto | null>(null);

    closed = output<void>();

    viewUrl = signal<string | null>(null);
    fallbackThumbUrl = signal<string | null>(null);
    loadingView = signal(false);
    loadFailed = signal(false);

    editing = signal(false);
    editDate = signal('');
    editPose = signal<PhotoPose>('front');
    maxDate = todayLocalYmd();
    editError = signal<string | null>(null);

    confirmDeleteOpen = signal(false);

    readonly isEditFutureDate = computed(() => this.editDate() > this.maxDate);
    readonly canSaveEdit = computed(() => {
        const current = this.photo();
        if (!current || this.store.busy() || !this.editDate() || this.isEditFutureDate()) {
            return false;
        }
        return this.editDate() !== isoToUtcYmd(current.takenAt) || this.editPose() !== current.pose;
    });

    private loadSequence = 0;

    constructor() {
        effect(() => {
            const current = this.photo();
            this.editing.set(false);
            this.confirmDeleteOpen.set(false);
            this.editError.set(null);
            this.loadFailed.set(false);

            if (!current) {
                this.viewUrl.set(null);
                this.fallbackThumbUrl.set(null);
                this.loadingView.set(false);
                return;
            }

            this.maxDate = todayLocalYmd();
            this.editDate.set(isoToUtcYmd(current.takenAt));
            this.editPose.set(current.pose);

            const cachedView = this.store.peekPhotoUrl(current.id, 'view');
            this.fallbackThumbUrl.set(this.store.peekPhotoUrl(current.id, 'thumb'));
            if (cachedView) {
                this.viewUrl.set(cachedView);
                this.loadingView.set(false);
                return;
            }

            this.viewUrl.set(null);
            this.loadingView.set(true);
            const requestSeq = ++this.loadSequence;

            void this.store
                .getPhotoUrl(current.id, 'view')
                .then((url) => {
                    if (requestSeq === this.loadSequence && this.photo()?.id === current.id) {
                        this.viewUrl.set(url);
                    }
                })
                .catch(() => {
                    if (requestSeq === this.loadSequence && this.photo()?.id === current.id) {
                        this.loadFailed.set(true);
                    }
                })
                .finally(() => {
                    if (requestSeq === this.loadSequence) {
                        this.loadingView.set(false);
                    }
                });
        });
    }

    startEditing(): void {
        const current = this.photo();
        if (!current) return;
        this.editDate.set(isoToUtcYmd(current.takenAt));
        this.editPose.set(current.pose);
        this.editError.set(null);
        this.editing.set(true);
    }

    cancelEditing(): void {
        if (this.store.busy()) return;
        this.editing.set(false);
        this.editError.set(null);
    }

    async saveEdit(): Promise<void> {
        const current = this.photo();
        if (!current || !this.canSaveEdit()) return;

        this.editError.set(null);
        const ok = await this.store.correctPhoto(current.id, this.editDate(), this.editPose());
        if (ok) {
            this.editing.set(false);
            this.closed.emit();
        } else {
            this.editError.set(this.store.galleryError() ?? 'No se ha podido actualizar la foto');
        }
    }

    async confirmDelete(): Promise<void> {
        const current = this.photo();
        if (!current) return;

        const ok = await this.store.deletePhoto(current.id);
        this.confirmDeleteOpen.set(false);
        if (ok) {
            this.closed.emit();
        }
    }

    close(): void {
        if (this.store.busy() || this.confirmDeleteOpen()) return;
        this.closed.emit();
    }

    onEscape(): void {
        if (!this.photo() || this.confirmDeleteOpen()) return;
        if (this.editing()) {
            this.cancelEditing();
        } else {
            this.close();
        }
    }
}
