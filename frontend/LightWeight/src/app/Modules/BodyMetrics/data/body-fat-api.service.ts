import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../Environments/Environment';
import { Sex } from '../../UserProfile/data/user-profile-api.service';
import { PhotoPose } from './progress-photos-api.service';

export type BodyFatSource = 'PhotoAi' | 'Bioimpedance' | 'Dexa' | 'Manual';

export interface BodyFatEntry {
    id: string;
    /** ISO date in UTC */
    measuredAt: string;
    percentage: number;
    source: BodyFatSource;
    minPercentage: number | null;
    maxPercentage: number | null;
    reliabilityScore: number | null;
    notes: string | null;
}

export interface SaveBodyFatRequest {
    measuredAt: string;
    percentage: number;
    source: BodyFatSource;
    minPercentage?: number | null;
    maxPercentage?: number | null;
    reliabilityScore?: number | null;
    notes?: string | null;
}

export interface BodyFatEstimationQuota {
    isEnabled: boolean;
    monthlyLimit: number;
    usedThisMonth: number;
    remainingThisMonth: number;
    globalQuotaAvailable: boolean;
    resetsAtUtc: string;
}

export interface EstimateBodyFatFromPhotosParams {
    sex: Sex;
    /** Calendar date YYYY-MM-DD */
    checkInDate: string;
    currentPhotos: Partial<Record<PhotoPose, Blob>>;
    previousCheckInDate?: string | null;
    previousPercentage?: number | null;
    previousPhotos?: Partial<Record<PhotoPose, Blob>> | null;
}

export interface EstimateBodyFatFromPhotosResult {
    estimable: boolean;
    estimatedPercentage: number | null;
    minPercentage: number | null;
    maxPercentage: number | null;
    reliabilityScore: number | null;
    explanation: string | null;
    comparisonNotes: string | null;
    qualityIssues: string[];
    rejectionReason: string | null;
    remainingThisMonth: number;
}

export const BODY_FAT_SOURCES: { value: BodyFatSource; label: string; shortLabel: string }[] = [
    { value: 'PhotoAi', label: 'IA (Fotos)', shortLabel: 'IA Fotos' },
    { value: 'Bioimpedance', label: 'Báscula / Bioimpedancia', shortLabel: 'Bioimpedancia' },
    { value: 'Dexa', label: 'DEXA', shortLabel: 'DEXA' },
    { value: 'Manual', label: 'Manual / Otro', shortLabel: 'Manual' },
];

export function bodyFatSourceLabel(source: string): string {
    return BODY_FAT_SOURCES.find((s) => s.value === source)?.shortLabel ?? source;
}

@Service()
export class BodyFatApiService {
    private http = inject(HttpClient);
    private baseUrl = `${environment.apiUrl}/bodymetrics/body-fat`;

    getHistory(): Observable<BodyFatEntry[]> {
        return this.http.get<BodyFatEntry[]>(this.baseUrl);
    }

    register(request: SaveBodyFatRequest): Observable<{ id: string }> {
        return this.http.post<{ id: string }>(this.baseUrl, request);
    }

    correct(measurementId: string, request: SaveBodyFatRequest): Observable<void> {
        return this.http.put<void>(`${this.baseUrl}/${measurementId}`, request);
    }

    delete(measurementId: string): Observable<void> {
        return this.http.delete<void>(`${this.baseUrl}/${measurementId}`);
    }

    getQuota(): Observable<BodyFatEstimationQuota> {
        return this.http.get<BodyFatEstimationQuota>(`${this.baseUrl}/quota`);
    }

    estimateFromPhotos(params: EstimateBodyFatFromPhotosParams): Observable<EstimateBodyFatFromPhotosResult> {
        const form = new FormData();
        form.append('sex', params.sex);
        form.append('checkInDate', params.checkInDate);

        appendPoseBlob(form, 'currentFront', params.currentPhotos.front);
        appendPoseBlob(form, 'currentSide', params.currentPhotos.side);
        appendPoseBlob(form, 'currentBack', params.currentPhotos.back);

        if (params.previousCheckInDate) {
            form.append('previousCheckInDate', params.previousCheckInDate);
        }
        if (params.previousPercentage !== null && params.previousPercentage !== undefined) {
            form.append('previousPercentage', String(params.previousPercentage));
        }
        if (params.previousPhotos) {
            appendPoseBlob(form, 'previousFront', params.previousPhotos.front);
            appendPoseBlob(form, 'previousSide', params.previousPhotos.side);
            appendPoseBlob(form, 'previousBack', params.previousPhotos.back);
        }

        return this.http.post<EstimateBodyFatFromPhotosResult>(`${this.baseUrl}/estimate-from-photos`, form);
    }
}

function appendPoseBlob(form: FormData, fieldName: string, blob: Blob | undefined): void {
    if (!blob) return;
    const ext = blob.type === 'image/webp' ? 'webp' : blob.type === 'image/png' ? 'png' : 'jpg';
    form.append(fieldName, blob, `${fieldName}.${ext}`);
}
