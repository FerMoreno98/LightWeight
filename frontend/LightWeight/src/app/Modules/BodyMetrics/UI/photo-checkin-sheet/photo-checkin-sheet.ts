import { Component, computed, effect, inject, input, OnDestroy, output, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { PhotoPose } from '../../data/progress-photos-api.service';
import { ProgressPhotosStore } from '../../state/progress-photos.store';
import { PHOTO_POSES, todayLocalYmd } from '../photos-panel/photo-utils';

/**
 * Sheet/modal for uploading a progress photo check-in:
 * one date (default today) and up to 3 poses (front, side, back; any 1..3 can be filled).
 * Every photo is resized, stripped of EXIF and encrypted locally before upload.
 */
@Component({
    selector: 'app-photo-checkin-sheet',
    standalone: true,
    imports: [FormsModule],
    templateUrl: './photo-checkin-sheet.html',
    styleUrl: './photo-checkin-sheet.css',
    host: {
        '(document:keydown.escape)': 'onEscape()',
    },
})
export class PhotoCheckInSheet implements OnDestroy {
    protected readonly store = inject(ProgressPhotosStore);
    protected readonly poses = PHOTO_POSES;

    open = input(false);
    /** Optional pre-filled YYYY-MM-DD date (e.g. when tapping an empty pose slot on an existing check-in) */
    initialDate = input<string | null>(null);

    closed = output<void>();
    uploaded = output<void>();

    date = signal(todayLocalYmd());
    maxDate = todayLocalYmd();
    selectedFiles = signal<Partial<Record<PhotoPose, File>>>({});
    previews = signal<Partial<Record<PhotoPose, string>>>({});
    error = signal<string | null>(null);

    readonly selectedCount = computed(() => Object.keys(this.selectedFiles()).length);
    readonly isFutureDate = computed(() => this.date() > this.maxDate);
    readonly canSubmit = computed(
        () => !this.store.uploading() && this.selectedCount() > 0 && !!this.date() && !this.isFutureDate()
    );

    constructor() {
        effect(() => {
            if (this.open()) {
                this.maxDate = todayLocalYmd();
                this.date.set(this.initialDate() ?? this.maxDate);
                this.error.set(null);
            }
        });
    }

    ngOnDestroy(): void {
        this.revokeAllPreviews();
    }

    onFileSelected(pose: PhotoPose, event: Event): void {
        const inputEl = event.target as HTMLInputElement;
        const file = inputEl.files?.[0];
        // Reset native input so selecting the same file again after removing triggers (change)
        inputEl.value = '';
        if (!file) {
            return;
        }

        this.error.set(null);
        this.revokePreview(pose);

        const previewUrl = URL.createObjectURL(file);
        this.selectedFiles.update((map) => ({ ...map, [pose]: file }));
        this.previews.update((map) => ({ ...map, [pose]: previewUrl }));
    }

    removePose(pose: PhotoPose): void {
        if (this.store.uploading()) return;
        this.revokePreview(pose);
        this.selectedFiles.update((map) => {
            const next = { ...map };
            delete next[pose];
            return next;
        });
        this.previews.update((map) => {
            const next = { ...map };
            delete next[pose];
            return next;
        });
    }

    async submit(): Promise<void> {
        if (!this.canSubmit()) return;

        this.error.set(null);
        const result = await this.store.uploadCheckIn(this.date(), this.selectedFiles());

        for (const pose of result.uploaded) {
            this.removePose(pose);
        }

        if (result.failed.length === 0 && result.uploaded.length > 0) {
            this.uploaded.emit();
            this.close(true);
            return;
        }

        if (result.errorMessage) {
            this.error.set(result.errorMessage);
        }
    }

    close(force = false): void {
        if (!force && this.store.uploading()) return;
        this.revokeAllPreviews();
        this.selectedFiles.set({});
        this.previews.set({});
        this.error.set(null);
        this.closed.emit();
    }

    onEscape(): void {
        if (this.open()) {
            this.close();
        }
    }

    private revokePreview(pose: PhotoPose): void {
        const existing = this.previews()[pose];
        if (existing) {
            URL.revokeObjectURL(existing);
        }
    }

    private revokeAllPreviews(): void {
        for (const url of Object.values(this.previews())) {
            if (url) {
                URL.revokeObjectURL(url);
            }
        }
    }
}
