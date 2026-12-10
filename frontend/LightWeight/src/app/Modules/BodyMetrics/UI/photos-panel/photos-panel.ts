import { Component, computed, inject, OnInit, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { ProgressPhotosStore } from '../../state/progress-photos.store';

/** Minimum recommended length for the non-recoverable photo encryption password */
export const MIN_PHOTO_PASSWORD_LENGTH = 8;

/** Exact phrase the user must type to permanently wipe all photos and reset a forgotten vault */
export const RESET_VAULT_CONFIRMATION_PHRASE =
    'Estoy seguro de que quiero borrar mis imágenes permanentemente';

/**
 * Container for the "Fotos" tab inside BodyMetrics:
 * handles creating the E2E photo vault, unlocking it on the current device,
 * changing the photo password and resetting a forgotten vault.
 */
@Component({
    selector: 'app-photos-panel',
    standalone: true,
    imports: [FormsModule],
    templateUrl: './photos-panel.html',
    styleUrl: './photos-panel.css',
    host: {
        '(document:keydown.escape)': 'onEscape()',
    },
})
export class PhotosPanel implements OnInit {
    protected readonly store = inject(ProgressPhotosStore);
    protected readonly minPasswordLength = MIN_PHOTO_PASSWORD_LENGTH;
    protected readonly resetPhrase = RESET_VAULT_CONFIRMATION_PHRASE;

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

    ngOnInit(): void {
        void this.store.init();
    }

    retry(): void {
        void this.store.init(true);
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
        }
    }
}
