import { Component, computed, effect, inject, OnDestroy, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { NearestWeightDto, PhotoCheckInDto, PhotoItemDto, PhotoPose } from '../../data/progress-photos-api.service';
import { BodyFatStore } from '../../state/body-fat.store';
import { ProgressPhotosStore } from '../../state/progress-photos.store';
import { PhotoBodyFatSheet } from '../photo-bodyfat-sheet/photo-bodyfat-sheet';
import { PhotoCheckInSheet } from '../photo-checkin-sheet/photo-checkin-sheet';
import { PhotoCompareSheet } from '../photo-compare-sheet/photo-compare-sheet';
import { PhotoViewerDialog } from '../photo-viewer-dialog/photo-viewer-dialog';
import {
    formatCheckInDate,
    formatShortUtcDay,
    formatWeightKg,
    PHOTO_POSES,
    poseLabel,
} from './photo-utils';

/** Minimum recommended length for the non-recoverable photo encryption password */
export const MIN_PHOTO_PASSWORD_LENGTH = 8;

/** Exact phrase the user must type to permanently wipe all photos and reset a forgotten vault */
export const RESET_VAULT_CONFIRMATION_PHRASE =
    'Estoy seguro de que quiero borrar mis imágenes permanentemente';

export type PoseFilter = 'all' | PhotoPose;

export interface FilteredPhotoCard {
    photo: PhotoItemDto;
    date: string;
    nearestWeight: NearestWeightDto | null;
}

/**
 * Container for the "Fotos" tab inside BodyMetrics:
 * - Vault lifecycle: create password, unlock on this device, change password, destructive reset.
 * - Unlocked view (Option A): check-in gallery grouped by day (3 pose columns), pose filter,
 *   "+ Check-in" upload sheet and full-resolution photo viewer with edit/delete.
 */
@Component({
    selector: 'app-photos-panel',
    standalone: true,
    imports: [FormsModule, PhotoBodyFatSheet, PhotoCheckInSheet, PhotoCompareSheet, PhotoViewerDialog],
    templateUrl: './photos-panel.html',
    styleUrl: './photos-panel.css',
    host: {
        '(document:keydown.escape)': 'onEscape()',
    },
})
export class PhotosPanel implements OnInit, OnDestroy {
    protected readonly store = inject(ProgressPhotosStore);
    protected readonly bodyFatStore = inject(BodyFatStore);
    protected readonly minPasswordLength = MIN_PHOTO_PASSWORD_LENGTH;
    protected readonly resetPhrase = RESET_VAULT_CONFIRMATION_PHRASE;
    protected readonly poses = PHOTO_POSES;
    protected readonly poseLabel = poseLabel;
    protected readonly formatCheckInDate = formatCheckInDate;
    protected readonly formatShortUtcDay = formatShortUtcDay;
    protected readonly formatWeightKg = formatWeightKg;

    // Create vault form
    createPassword = signal('');
    createConfirm = signal('');
    showCreatePassword = signal(false);

    // Unlock vault form
    unlockPassword = signal('');
    showUnlockPassword = signal(false);

    // Change password modal
    changePasswordOpen = signal(false);
    currentPassword = signal('');
    newPassword = signal('');
    confirmNewPassword = signal('');
    showChangePasswords = signal(false);
    passwordChangedNotice = signal(false);

    // Reset ("forgot password") modal
    resetModalOpen = signal(false);
    resetPhraseInput = signal('');

    // Gallery, upload sheet, viewer & comparator state
    poseFilter = signal<PoseFilter>('all');
    checkInSheetOpen = signal(false);
    checkInInitialDate = signal<string | null>(null);
    viewingPhoto = signal<{ photo: PhotoItemDto; nearestWeight: NearestWeightDto | null } | null>(null);

    compareSelecting = signal(false);
    compareSelectedIds = signal<string[]>([]);
    compareSheetOpen = signal(false);
    compareInitialPair = signal<[string | null, string | null]>([null, null]);

    // Visual body fat AI estimation sheet state
    estimatingCheckIn = signal<PhotoCheckInDto | null>(null);
    estimatingPreviousCheckIn = signal<PhotoCheckInDto | null>(null);

    thumbUrls = signal<Record<string, string>>({});
    failedThumbs = signal<Record<string, boolean>>({});

    private destroyed = false;

    readonly createTooShort = computed(
        () => this.createPassword().length > 0 && this.createPassword().length < MIN_PHOTO_PASSWORD_LENGTH
    );
    readonly createMismatch = computed(
        () => this.createConfirm().length > 0 && this.createPassword() !== this.createConfirm()
    );
    readonly canCreateVault = computed(
        () =>
            !this.store.busy() &&
            this.createPassword().length >= MIN_PHOTO_PASSWORD_LENGTH &&
            this.createPassword() === this.createConfirm()
    );

    readonly canUnlock = computed(() => !this.store.busy() && this.unlockPassword().length > 0);

    readonly newPasswordTooShort = computed(
        () => this.newPassword().length > 0 && this.newPassword().length < MIN_PHOTO_PASSWORD_LENGTH
    );
    readonly newPasswordMismatch = computed(
        () => this.confirmNewPassword().length > 0 && this.newPassword() !== this.confirmNewPassword()
    );
    readonly canChangePassword = computed(
        () =>
            !this.store.busy() &&
            this.currentPassword().length > 0 &&
            this.newPassword().length >= MIN_PHOTO_PASSWORD_LENGTH &&
            this.newPassword() === this.confirmNewPassword()
    );

    readonly resetPhraseMatches = computed(
        () => this.resetPhraseInput().trim() === RESET_VAULT_CONFIRMATION_PHRASE
    );
    readonly canConfirmReset = computed(() => !this.store.busy() && this.resetPhraseMatches());

    /** At least two photos are needed to compare side by side */
    readonly canCompare = computed(() => {
        if (this.store.totalSessions() >= 2) {
            return true;
        }
        let count = 0;
        for (const session of this.store.sessions()) {
            count += session.photos.length;
            if (count >= 2) return true;
        }
        return false;
    });

    /** Flattened photo cards used when the user filters by a single pose */
    readonly filteredPoseCards = computed<FilteredPhotoCard[]>(() => {
        const filter = this.poseFilter();
        if (filter === 'all') {
            return [];
        }
        const cards: FilteredPhotoCard[] = [];
        for (const session of this.store.sessions()) {
            for (const photo of session.photos) {
                if (photo.pose === filter) {
                    cards.push({
                        photo,
                        date: session.date,
                        nearestWeight: session.nearestWeight,
                    });
                }
            }
        }
        return cards;
    });

    constructor() {
        // Decrypt and cache thumbnail object URLs as sessions arrive while unlocked
        effect(() => {
            if (this.store.status() !== 'unlocked') {
                this.thumbUrls.set({});
                this.failedThumbs.set({});
                return;
            }
            const sessions = this.store.sessions();
            this.ensureThumbnailsLoaded(sessions);
        });
    }

    ngOnInit(): void {
        void this.store.init();
        void this.bodyFatStore.loadQuota();
    }

    ngOnDestroy(): void {
        this.destroyed = true;
        // Release decrypted blob: URLs whenever the user leaves the Photos tab
        this.store.revokeAllUrls();
    }

    retry(): void {
        void this.store.init(true);
    }

    photosForPose(session: PhotoCheckInDto, pose: PhotoPose): PhotoItemDto[] {
        return session.photos.filter((p) => p.pose === pose);
    }

    openCheckInSheet(dateYmd: string | null = null): void {
        this.checkInInitialDate.set(dateYmd);
        this.checkInSheetOpen.set(true);
    }

    closeCheckInSheet(): void {
        this.checkInSheetOpen.set(false);
        this.checkInInitialDate.set(null);
    }

    openViewer(photo: PhotoItemDto, nearestWeight: NearestWeightDto | null): void {
        this.viewingPhoto.set({ photo, nearestWeight });
    }

    closeViewer(): void {
        this.viewingPhoto.set(null);
    }

    /** Handles photo tap: either toggles selection in compare mode or opens the full viewer */
    onPhotoClick(photo: PhotoItemDto, nearestWeight: NearestWeightDto | null): void {
        if (!this.compareSelecting()) {
            this.openViewer(photo, nearestWeight);
            return;
        }

        const current = this.compareSelectedIds();
        if (current.includes(photo.id)) {
            this.compareSelectedIds.set(current.filter((id) => id !== photo.id));
            return;
        }

        const next = [...current, photo.id].slice(0, 2);
        this.compareSelectedIds.set(next);

        if (next.length === 2) {
            this.compareInitialPair.set([next[0], next[1]]);
            this.compareSheetOpen.set(true);
        }
    }

    compareSelectionIndex(photoId: string): number {
        return this.compareSelectedIds().indexOf(photoId) + 1;
    }

    toggleCompareMode(): void {
        if (this.compareSelecting()) {
            this.cancelCompareMode();
        } else {
            this.compareSelectedIds.set([]);
            this.compareSelecting.set(true);
        }
    }

    cancelCompareMode(): void {
        this.compareSelecting.set(false);
        this.compareSelectedIds.set([]);
    }

    openCompareFromHistory(): void {
        this.compareInitialPair.set([null, null]);
        this.compareSheetOpen.set(true);
    }

    closeCompareSheet(): void {
        this.compareSheetOpen.set(false);
        this.compareSelecting.set(false);
        this.compareSelectedIds.set([]);
        this.compareInitialPair.set([null, null]);
    }

    openBodyFatSheet(session: PhotoCheckInDto): void {
        // Sessions are ordered newest-first, so the immediately older check-in sits right after it
        const sessions = this.store.sessions();
        const idx = sessions.findIndex((s) => s.date === session.date);
        const previous = idx >= 0 && idx + 1 < sessions.length ? sessions[idx + 1] : null;
        this.estimatingCheckIn.set(session);
        this.estimatingPreviousCheckIn.set(previous);
    }

    closeBodyFatSheet(): void {
        this.estimatingCheckIn.set(null);
        this.estimatingPreviousCheckIn.set(null);
    }

    async submitCreateVault(): Promise<void> {
        if (!this.canCreateVault()) return;

        const ok = await this.store.createVault(this.createPassword());
        if (ok) {
            this.createPassword.set('');
            this.createConfirm.set('');
            this.showCreatePassword.set(false);
        }
    }

    async submitUnlock(): Promise<void> {
        if (!this.canUnlock()) return;

        const ok = await this.store.unlock(this.unlockPassword());
        this.unlockPassword.set('');
        if (ok) {
            this.showUnlockPassword.set(false);
        }
    }

    openResetModal(): void {
        this.store.clearError();
        this.resetPhraseInput.set('');
        this.resetModalOpen.set(true);
    }

    closeResetModal(): void {
        if (this.store.busy()) return;
        this.resetModalOpen.set(false);
        this.resetPhraseInput.set('');
        this.store.clearError();
    }

    async confirmResetVault(): Promise<void> {
        if (!this.canConfirmReset()) return;

        const ok = await this.store.resetVault();
        if (ok) {
            this.resetModalOpen.set(false);
            this.resetPhraseInput.set('');
            this.unlockPassword.set('');
            this.passwordChangedNotice.set(false);
        }
    }

    openChangePasswordModal(): void {
        this.store.clearError();
        this.passwordChangedNotice.set(false);
        this.currentPassword.set('');
        this.newPassword.set('');
        this.confirmNewPassword.set('');
        this.showChangePasswords.set(false);
        this.changePasswordOpen.set(true);
    }

    closeChangePasswordModal(): void {
        if (this.store.busy()) return;
        this.changePasswordOpen.set(false);
        this.currentPassword.set('');
        this.newPassword.set('');
        this.confirmNewPassword.set('');
        this.showChangePasswords.set(false);
        this.store.clearError();
    }

    async submitChangePassword(): Promise<void> {
        if (!this.canChangePassword()) return;

        const ok = await this.store.changePassword(this.currentPassword(), this.newPassword());
        if (ok) {
            this.changePasswordOpen.set(false);
            this.currentPassword.set('');
            this.newPassword.set('');
            this.confirmNewPassword.set('');
            this.showChangePasswords.set(false);
            this.passwordChangedNotice.set(true);
        }
    }

    onEscape(): void {
        if (this.resetModalOpen()) {
            this.closeResetModal();
        } else if (this.changePasswordOpen()) {
            this.closeChangePasswordModal();
        } else if (this.compareSelecting() && !this.compareSheetOpen()) {
            this.cancelCompareMode();
        }
    }

    private ensureThumbnailsLoaded(sessions: readonly PhotoCheckInDto[]): void {
        const currentUrls = this.thumbUrls();
        const currentFailed = this.failedThumbs();

        for (const session of sessions) {
            for (const photo of session.photos) {
                if (currentUrls[photo.id] || currentFailed[photo.id]) {
                    continue;
                }

                const cached = this.store.peekPhotoUrl(photo.id, 'thumb');
                if (cached) {
                    this.thumbUrls.update((map) => ({ ...map, [photo.id]: cached }));
                    continue;
                }

                void this.store
                    .getPhotoUrl(photo.id, 'thumb')
                    .then((url) => {
                        if (!this.destroyed) {
                            this.thumbUrls.update((map) => ({ ...map, [photo.id]: url }));
                        }
                    })
                    .catch(() => {
                        if (!this.destroyed) {
                            this.failedThumbs.update((map) => ({ ...map, [photo.id]: true }));
                        }
                    });
            }
        }
    }
}
