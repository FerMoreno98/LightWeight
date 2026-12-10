import { HttpClient, HttpErrorResponse, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { catchError, Observable, of, throwError } from 'rxjs';
import { environment } from '../../../../Environments/Environment';
import { PhotoVaultPayload } from './photo-crypto.service';

export type PhotoPose = 'front' | 'side' | 'back';
export type PhotoFileVariant = 'thumb' | 'view';

export interface PhotoVaultDto extends PhotoVaultPayload {
    createdAt: string;
    updatedAt: string;
}

export interface NearestWeightDto {
    weight: number;
    measuredAt: string;
    isExactDay: boolean;
}

export interface PhotoItemDto {
    id: string;
    takenAt: string;
    pose: PhotoPose;
    thumbSize: number;
    viewSize: number;
    uploadedAt: string;
}

export interface PhotoCheckInDto {
    /** Calendar date in YYYY-MM-DD (UTC) */
    date: string;
    photos: PhotoItemDto[];
    nearestWeight: NearestWeightDto | null;
}

export interface ProgressPhotoHistoryDto {
    sessions: PhotoCheckInDto[];
    totalSessions: number;
    hasMore: boolean;
}

export interface UploadProgressPhotoParams {
    thumb: Blob;
    view: Blob;
    /** ISO-8601 UTC timestamp */
    takenAt: string;
    pose: PhotoPose;
}

@Service()
export class ProgressPhotosApiService {
    private http = inject(HttpClient);
    private baseUrl = `${environment.apiUrl}/bodymetrics/photos`;

    /** Returns the user's photo vault metadata, or null if the user has not created one yet (404) */
    getVault(): Observable<PhotoVaultDto | null> {
        return this.http.get<PhotoVaultDto>(`${this.baseUrl}/vault`).pipe(
            catchError((error: unknown) => {
                if (error instanceof HttpErrorResponse && error.status === 404) {
                    return of(null);
                }
                return throwError(() => error);
            })
        );
    }

    createVault(payload: PhotoVaultPayload): Observable<{ id: string }> {
        return this.http.post<{ id: string }>(`${this.baseUrl}/vault`, payload);
    }

    changeVaultPassword(payload: PhotoVaultPayload): Observable<void> {
        return this.http.put<void>(`${this.baseUrl}/vault`, payload);
    }

    /** Destructively deletes the user's photo vault and every uploaded progress photo */
    resetVault(): Observable<void> {
        return this.http.delete<void>(`${this.baseUrl}/vault`);
    }

    /** Paginated history of check-ins (grouped by UTC calendar date) with nearest weight */
    getHistory(skip?: number, take?: number): Observable<ProgressPhotoHistoryDto> {
        let params = new HttpParams();
        if (skip !== undefined) {
            params = params.set('skip', skip);
        }
        if (take !== undefined) {
            params = params.set('take', take);
        }
        return this.http.get<ProgressPhotoHistoryDto>(this.baseUrl, { params });
    }

    /** Full check-in index (every date & photo metadata) used by the side-by-side comparator */
    getCheckIns(): Observable<PhotoCheckInDto[]> {
        return this.http.get<PhotoCheckInDto[]>(`${this.baseUrl}/checkins`);
    }

    /** Uploads one client-side encrypted progress photo (thumb + view blobs) */
    uploadPhoto(params: UploadProgressPhotoParams): Observable<{ id: string }> {
        const form = new FormData();
        form.append('thumb', params.thumb, 'photo.thumb');
        form.append('view', params.view, 'photo.view');
        form.append('takenAt', params.takenAt);
        form.append('pose', params.pose);
        return this.http.post<{ id: string }>(this.baseUrl, form);
    }

    /** Downloads the encrypted ciphertext blob for a photo variant ('thumb' or 'view') */
    getPhotoFile(photoId: string, size: PhotoFileVariant): Observable<Blob> {
        const params = new HttpParams().set('size', size);
        return this.http.get(`${this.baseUrl}/${photoId}/file`, {
            params,
            responseType: 'blob',
        });
    }

    correctPhoto(photoId: string, takenAt: string, pose: PhotoPose): Observable<void> {
        return this.http.put<void>(`${this.baseUrl}/${photoId}`, { takenAt, pose });
    }

    deletePhoto(photoId: string): Observable<void> {
        return this.http.delete<void>(`${this.baseUrl}/${photoId}`);
    }
}
