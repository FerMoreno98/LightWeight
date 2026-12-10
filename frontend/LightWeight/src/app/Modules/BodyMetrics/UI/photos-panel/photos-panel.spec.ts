import { signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { vi } from 'vitest';
import { PhotoCheckInDto } from '../../data/progress-photos-api.service';
import { PhotoVaultStatus, ProgressPhotosStore } from '../../state/progress-photos.store';
import { PhotosPanel, RESET_VAULT_CONFIRMATION_PHRASE } from './photos-panel';

class MockProgressPhotosStore {
    status = signal<PhotoVaultStatus>('no-vault');
    busy = signal(false);
    error = signal<string | null>(null);
    vault = signal(null);

    sessions = signal<PhotoCheckInDto[]>([]);
    allCheckIns = signal<PhotoCheckInDto[]>([]);
    loadingCheckIns = signal(false);
    perimeters = signal([]);
    totalSessions = signal(0);
    hasMore = signal(false);
    galleryLoaded = signal(true);
    loadingGallery = signal(false);
    loadingMore = signal(false);
    galleryError = signal<string | null>(null);
    uploading = signal(false);
    uploadProgress = signal<{ current: number; total: number } | null>(null);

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
    loadHistory = vi.fn(async () => true);
    loadMore = vi.fn(async () => true);
    loadComparatorData = vi.fn(async () => undefined);
    uploadCheckIn = vi.fn(async () => ({ uploaded: [], failed: [], errorMessage: null }));
    correctPhoto = vi.fn(async () => true);
    deletePhoto = vi.fn(async () => true);
    peekPhotoUrl = vi.fn(() => null);
    getPhotoUrl = vi.fn(async (id: string, variant: string) => `blob:${id}:${variant}`);
    revokeAllUrls = vi.fn();
    clearError = vi.fn(() => this.error.set(null));
    clearGalleryError = vi.fn(() => this.galleryError.set(null));
}

const sampleSessions: PhotoCheckInDto[] = [
    {
        date: '2026-12-10',
        nearestWeight: { weight: 78.4, measuredAt: '2026-12-10T08:00:00Z', isExactDay: true },
        photos: [
            {
                id: 'p-front',
                takenAt: '2026-12-10T12:00:00Z',
                pose: 'front',
                thumbSize: 200,
                viewSize: 1200,
                uploadedAt: '2026-12-10T12:00:00Z',
            },
            {
                id: 'p-back',
                takenAt: '2026-12-10T12:00:00Z',
                pose: 'back',
                thumbSize: 210,
                viewSize: 1300,
                uploadedAt: '2026-12-10T12:01:00Z',
            },
        ],
    },
];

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

        component.createPassword.set('1234567');
        component.createConfirm.set('1234567');
        fixture.detectChanges();
        expect(component.createTooShort()).toBe(true);
        expect(submitButton.disabled).toBe(true);

        component.createPassword.set('clave-segura-1');
        component.createConfirm.set('clave-distinta');
        fixture.detectChanges();
        expect(component.createMismatch()).toBe(true);
        expect(submitButton.disabled).toBe(true);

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

        component.openResetModal();
        fixture.detectChanges();

        const confirmBtn = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
            .find((b) => b.textContent?.includes('Borrar todas mis fotos'))!;
        expect(confirmBtn).toBeDefined();
        expect(confirmBtn.disabled).toBe(true);

        component.resetPhraseInput.set('Estoy seguro de que quiero borrar mis imagenes permanentemente');
        fixture.detectChanges();
        expect(confirmBtn.disabled).toBe(true);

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

    it('renders check-in gallery with nearest weight, decrypts thumbnails, filters by pose and revokes URLs on destroy', async () => {
        store.status.set('unlocked');
        store.sessions.set(sampleSessions);
        fixture.detectChanges();
        await new Promise((r) => setTimeout(r));
        fixture.detectChanges();

        const text = fixture.nativeElement.textContent as string;
        expect(text).toContain('78,4 kg');
        expect(text).toContain('2 fotos');
        expect(store.getPhotoUrl).toHaveBeenCalledWith('p-front', 'thumb');
        expect(store.getPhotoUrl).toHaveBeenCalledWith('p-back', 'thumb');

        // Filter to a pose with photos
        component.poseFilter.set('front');
        fixture.detectChanges();
        expect(component.filteredPoseCards()).toHaveLength(1);
        expect(component.filteredPoseCards()[0].photo.id).toBe('p-front');

        // Filter to a pose without photos
        component.poseFilter.set('side');
        fixture.detectChanges();
        expect(fixture.nativeElement.textContent).toContain('No hay fotos de pose lateral');

        // Leaving the tab revokes all decrypted object URLs
        fixture.destroy();
        expect(store.revokeAllUrls).toHaveBeenCalledTimes(1);
    });

    it('opens the side-by-side comparator once the user selects two photos in compare mode', () => {
        store.status.set('unlocked');
        store.sessions.set(sampleSessions);
        fixture.detectChanges();

        expect(component.canCompare()).toBe(true);

        component.toggleCompareMode();
        expect(component.compareSelecting()).toBe(true);

        const [first, second] = sampleSessions[0].photos;
        component.onPhotoClick(first, sampleSessions[0].nearestWeight);
        expect(component.compareSelectedIds()).toEqual([first.id]);
        expect(component.compareSheetOpen()).toBe(false);

        component.onPhotoClick(second, sampleSessions[0].nearestWeight);
        expect(component.compareSheetOpen()).toBe(true);
        expect(component.compareInitialPair()).toEqual([first.id, second.id]);
    });
});
