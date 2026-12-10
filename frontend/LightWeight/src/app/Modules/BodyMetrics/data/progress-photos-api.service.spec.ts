import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { firstValueFrom } from 'rxjs';
import { environment } from '../../../../Environments/Environment';
import { ProgressPhotosApiService } from './progress-photos-api.service';

const baseUrl = `${environment.apiUrl}/bodymetrics/photos`;

describe('ProgressPhotosApiService', () => {
    let api: ProgressPhotosApiService;
    let backend: HttpTestingController;

    beforeEach(() => {
        TestBed.configureTestingModule({
            providers: [provideHttpClient(), provideHttpClientTesting()],
        });
        api = TestBed.inject(ProgressPhotosApiService);
        backend = TestBed.inject(HttpTestingController);
    });

    afterEach(() => backend.verify());

    it('returns null from getVault when the server responds 404 and rethrows 500', async () => {
        const missing = firstValueFrom(api.getVault());
        backend.expectOne(`${baseUrl}/vault`).flush(null, { status: 404, statusText: 'Not Found' });
        expect(await missing).toBeNull();

        const serverError = firstValueFrom(api.getVault());
        backend.expectOne(`${baseUrl}/vault`).flush(null, { status: 500, statusText: 'Server Error' });
        await expect(serverError).rejects.toMatchObject({ status: 500 });
    });

    it('sends multipart FormData with thumb, view, takenAt and pose on uploadPhoto', async () => {
        const thumb = new Blob([new Uint8Array(32)], { type: 'application/octet-stream' });
        const view = new Blob([new Uint8Array(64)], { type: 'application/octet-stream' });

        const promise = firstValueFrom(
            api.uploadPhoto({
                thumb,
                view,
                takenAt: '2026-12-10T10:00:00Z',
                pose: 'front',
            })
        );

        const req = backend.expectOne(baseUrl);
        expect(req.request.method).toBe('POST');
        expect(req.request.body).toBeInstanceOf(FormData);
        const form = req.request.body as FormData;
        expect(form.get('takenAt')).toBe('2026-12-10T10:00:00Z');
        expect(form.get('pose')).toBe('front');
        expect(form.get('thumb')).toBeInstanceOf(Blob);
        expect(form.get('view')).toBeInstanceOf(Blob);

        req.flush({ id: 'photo-1' });
        expect(await promise).toEqual({ id: 'photo-1' });
    });

    it('downloads encrypted blobs with responseType blob and size query param', async () => {
        const payload = new Blob([new Uint8Array([1, 2, 3])], { type: 'application/octet-stream' });
        const promise = firstValueFrom(api.getPhotoFile('photo-42', 'thumb'));

        const req = backend.expectOne(`${baseUrl}/photo-42/file?size=thumb`);
        expect(req.request.method).toBe('GET');
        expect(req.request.responseType).toBe('blob');
        req.flush(payload);

        const result = await promise;
        expect(result).toBeInstanceOf(Blob);
        expect(result.size).toBe(3);
    });

    it('passes skip and take query parameters on getHistory', async () => {
        const promise = firstValueFrom(api.getHistory(10, 5));

        const req = backend.expectOne(`${baseUrl}?skip=10&take=5`);
        expect(req.request.method).toBe('GET');
        req.flush({ sessions: [], totalSessions: 12, hasMore: false });

        expect(await promise).toEqual({ sessions: [], totalSessions: 12, hasMore: false });
    });
});
