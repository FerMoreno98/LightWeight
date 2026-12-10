import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { PhotoVaultStatus, ProgressPhotosStore } from '../../state/progress-photos.store';
import { PhotosPanel, RESET_VAULT_CONFIRMATION_PHRASE } from './photos-panel';

class MockProgressPhotosStore {
    status = signal<PhotoVaultStatus>('no-vault');
    busy = signal(false);
    error = signal<string | null>(null);
    vault = signal(null);

    init = vi.fn(async () => undefined);
    createVault = vi.fn(async () => {
        this.status.set('unlocked');
        return true;
    });
    unlock = vi.fn(async () => {
        this.status.set('unlocked');
        return true;
    });
    changePassword = vi.fn(async () => true);
    resetVault = vi.fn(async () => {
        this.status.set('no-vault');
        return true;
    });
    clearError = vi.fn(() => this.error.set(null));
}

describe('PhotosPanel', () => {
    let fixture: ComponentFixture<PhotosPanel>;
    let component: PhotosPanel;
    let store: MockProgressPhotosStore;

    beforeEach(async () => {
        store = new MockProgressPhotosStore();

        await TestBed.configureTestingModule({
            imports: [PhotosPanel],
            providers: [{ provide: ProgressPhotosStore, useValue: store }],
        }).compileComponents();

        fixture = TestBed.createComponent(PhotosPanel);
        component = fixture.componentInstance;
        fixture.detectChanges();
    });

    it('renders the create-vault form with no-recovery warning and validates password rules', async () => {
        expect(store.init).toHaveBeenCalledTimes(1);
        const text = fixture.nativeElement.textContent as string;
        expect(text).toContain('Crea tu contraseña de fotos');
        expect(text).toContain('Sin clave de recuperación');

        const submitButton = fixture.nativeElement.querySelector('button[type="submit"]') as HTMLButtonElement;
        expect(submitButton.disabled).toBe(true);

        // Too short
        component.createPassword.set('1234567');
        component.createConfirm.set('1234567');
        fixture.detectChanges();
        expect(component.createTooShort()).toBe(true);
        expect(submitButton.disabled).toBe(true);

        // Mismatch
        component.createPassword.set('clave-segura-1');
        component.createConfirm.set('clave-distinta');
        fixture.detectChanges();
        expect(component.createMismatch()).toBe(true);
        expect(submitButton.disabled).toBe(true);

        // Matching & >= 8 chars
        component.createConfirm.set('clave-segura-1');
        fixture.detectChanges();
        expect(submitButton.disabled).toBe(false);

        await component.submitCreateVault();
        fixture.detectChanges();
        expect(store.createVault).toHaveBeenCalledWith('clave-segura-1');
        expect(component.createPassword()).toBe('');
        expect(fixture.nativeElement.textContent).toContain('Cifrado activo');
    });

    it('renders unlock screen when locked and requires the exact confirmation phrase to reset', async () => {
        store.status.set('locked');
        fixture.detectChanges();

        expect(fixture.nativeElement.textContent).toContain('Desbloquea tus fotos');

        // Open forgot-password modal
        component.openResetModal();
        fixture.detectChanges();

        const confirmBtn = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
            .find((b) => b.textContent?.includes('Borrar todas mis fotos'))!;
        expect(confirmBtn).toBeDefined();
        expect(confirmBtn.disabled).toBe(true);

        // Almost-matching phrase keeps button disabled
        component.resetPhraseInput.set('Estoy seguro de que quiero borrar mis imagenes permanentemente');
        fixture.detectChanges();
        expect(confirmBtn.disabled).toBe(true);

        // Exact phrase enables button and triggers resetVault
        component.resetPhraseInput.set(`  ${RESET_VAULT_CONFIRMATION_PHRASE}  `);
        fixture.detectChanges();
        expect(confirmBtn.disabled).toBe(false);

        await component.confirmResetVault();
        fixture.detectChanges();
        expect(store.resetVault).toHaveBeenCalledTimes(1);
        expect(component.resetModalOpen()).toBe(false);
        expect(fixture.nativeElement.textContent).toContain('Crea tu contraseña de fotos');
    });

    it('opens the change-password modal when unlocked and shows confirmation on success', async () => {
        store.status.set('unlocked');
        fixture.detectChanges();

        component.openChangePasswordModal();
        fixture.detectChanges();
        expect(fixture.nativeElement.textContent).toContain('Cambiar contraseña de fotos');

        component.currentPassword.set('clave-vieja');
        component.newPassword.set('clave-nueva-123');
        component.confirmNewPassword.set('clave-nueva-123');
        fixture.detectChanges();
        expect(component.canChangePassword()).toBe(true);

        await component.submitChangePassword();
        fixture.detectChanges();

        expect(store.changePassword).toHaveBeenCalledWith('clave-vieja', 'clave-nueva-123');
        expect(component.changePasswordOpen()).toBe(false);
        expect(component.passwordChangedNotice()).toBe(true);
        expect(fixture.nativeElement.textContent).toContain('Contraseña de fotos actualizada');
    });
});
