import { HttpClient } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../Environments/Environment';

/** An activity the user does now and then, with what has been done of it today */
export interface ActivityTemplate {
    id: string;
    name: string;
    /** Approximate kcal of doing it once */
    caloriesPerTime: number;
    minutesPerTime: number | null;
    description: string | null;
    timesToday: number;
    caloriesToday: number;
}

export interface ActivityTemplates {
    /** kcal of everything done today, also of the activities deleted afterwards */
    caloriesToday: number;
    templates: ActivityTemplate[];
}

export interface SaveActivityTemplateRequest {
    name: string;
    caloriesPerTime: number;
    minutesPerTime: number | null;
    description: string | null;
}

/** What was done of an activity in a day, with the values it had then */
export interface ActivityEntry {
    id: string;
    /** Calendar day of the user, YYYY-MM-DD */
    date: string;
    name: string;
    times: number;
    caloriesPerTime: number;
    minutesPerTime: number | null;
    totalCalories: number;
}

export interface CorrectActivityRequest {
    date: string;
    times: number;
    caloriesPerTime: number;
}

/** Same limits as the domain (ActivityLimits) */
export const MAX_CALORIES = 5000;
export const MAX_MINUTES = 1440;
export const MAX_TIMES = 100;

@Service()
export class NeatApiService {
    private http = inject(HttpClient);
    private baseUrl = `${environment.apiUrl}/neat`;

    getTemplates(): Observable<ActivityTemplates> {
        return this.http.get<ActivityTemplates>(`${this.baseUrl}/templates`);
    }

    createTemplate(request: SaveActivityTemplateRequest): Observable<{ id: string }> {
        return this.http.post<{ id: string }>(`${this.baseUrl}/templates`, request);
    }

    updateTemplate(templateId: string, request: SaveActivityTemplateRequest): Observable<void> {
        return this.http.put<void>(`${this.baseUrl}/templates/${templateId}`, request);
    }

    deleteTemplate(templateId: string): Observable<void> {
        return this.http.delete<void>(`${this.baseUrl}/templates/${templateId}`);
    }

    /** Adds one time today. No date is sent: the server sets it */
    addOne(templateId: string): Observable<{ timesToday: number }> {
        return this.http.post<{ timesToday: number }>(`${this.baseUrl}/templates/${templateId}/log`, null);
    }

    removeOne(templateId: string): Observable<{ timesToday: number }> {
        return this.http.delete<{ timesToday: number }>(`${this.baseUrl}/templates/${templateId}/log`);
    }

    /** The latest entries, from the most recent day */
    getHistory(): Observable<ActivityEntry[]> {
        return this.http.get<ActivityEntry[]>(`${this.baseUrl}/activities`);
    }

    correct(entryId: string, request: CorrectActivityRequest): Observable<void> {
        return this.http.put<void>(`${this.baseUrl}/activities/${entryId}`, request);
    }

    deleteEntry(entryId: string): Observable<void> {
        return this.http.delete<void>(`${this.baseUrl}/activities/${entryId}`);
    }
}
