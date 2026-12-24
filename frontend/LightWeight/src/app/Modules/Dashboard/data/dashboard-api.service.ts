import { HttpClient, HttpParams } from '@angular/common/http';
import { inject, Service } from '@angular/core';
import { Observable } from 'rxjs';
import { environment } from '../../../../Environments/Environment';

/** A body weight (kg) */
export interface WeightPoint {
    /** ISO date in UTC */
    measuredAt: string;
    weight: number;
}

/** Average of the weights of a week (Monday to Sunday, UTC) */
export interface WeeklyAverage {
    /** Monday 00:00 UTC, ISO */
    weekStart: string;
    average: number;
    /** Weights the average is made of */
    count: number;
}

export interface WeightEvolution {
    /** Every weight of the user, from the oldest */
    points: WeightPoint[];
    weeklyAverages: WeeklyAverage[];
}

/** A measurement of perimeters (cm) or skinfolds (mm): the date and one value per field, null if not measured */
export interface EvolutionPoint {
    /** ISO date in UTC */
    measuredAt: string;
    [field: string]: number | string | null;
}

/** Direct or AI-estimated body fat percentage (%) tagged with its source and optional reliability metadata */
export interface BodyFatEvolutionPoint {
    measuredAt: string;
    percentage: number;
    source: string;
    minPercentage: number | null;
    maxPercentage: number | null;
    reliabilityScore: number | null;
    notes: string | null;
}

// ---------------------------------------------------------------- Training

/** Sets per muscle group of a training week (keys: muscle group names of training, e.g. "Chest") */
export interface WeeklyVolume {
    microcycleId: string;
    weekNumber: number;
    /** Date of the first session of the week, ISO */
    startedAt: string;
    setsByMuscle: Record<string, number>;
}

/** Distinct training location present in finished sessions */
export interface TrainingLocationOption {
    id: string;
    name: string;
}

export interface DashboardTrainingLocations {
    locations: TrainingLocationOption[];
    hasUnassigned: boolean;
}

/** 'all' = every session, 'unassigned' = sessions without location, or a locationId GUID */
export type LocationFilter = 'all' | 'unassigned' | string;

/** A finished session with its workload (sets and average RPE), wellbeing (1-10) and surrounding nutrition */
export interface TrainingSessionSummary {
    sessionId: string;
    name: string;
    weekNumber: number;
    startedAt: string;
    totalSets: number;
    /** Average RPE of the sets with RPE above zero; null when none has RPE */
    averageRpe: number | null;
    motivation: number;
    sleep: number;
    doms: number;
    /** What the user ate around the session (FatSecret diary); null without diary around it */
    nutrition: SessionNutrition | null;
    locationId?: string | null;
    locationName?: string | null;
}

/** Each value is null when that day has no diary (or there is no body weight for the g/kg) */
export interface SessionNutrition {
    previousDayCalories: number | null;
    /** g of carbohydrate per kg of body weight, the day before */
    previousDayCarbohydratePerKg: number | null;
    sameDayCalories: number | null;
    /** Average of the 7 days before, g/kg (needs 4 days with diary) */
    proteinPerKgLast7Days: number | null;
}

// ---------------------------------------------------------------- Nutrition

/** A week of the diary (Monday to Sunday, calendar days of the user) */
export interface NutritionWeek {
    /** Monday, YYYY-MM-DD */
    weekStart: string;
    /** Average kcal of the days with diary */
    calories: number;
    /** Days with diary (1-7): a week with few is less reliable */
    daysLogged: number;
    /** Average protein per kg of body weight; null without any weigh-in */
    proteinPerKg: number | null;
}

export interface NutritionEvolution {
    /** Average kcal of every day with diary: the reference of the weeks. Null without diary */
    averageCalories: number | null;
    /** Average kcal of the days with diary of the last 28 days */
    recentCalories: number | null;
    weeks: NutritionWeek[];
}

// ---------------------------------------------------------------- Activity

/** Activities logged outside training in a week (Monday to Sunday). A week without any is not in the list */
export interface ActivityWeek {
    /** Monday, YYYY-MM-DD */
    weekStart: string;
    /** Approximate kcal of the whole week */
    calories: number;
    times: number;
    /** Days with some activity (1-7) */
    activeDays: number;
}

export type RepZone = 'Strength' | 'Hypertrophy' | 'Endurance';

/** An exercise of the user, for the list of Progreso */
export interface ExerciseSummary {
    exerciseId: string;
    name: string;
    /** Last time it was performed, in the whole history */
    lastPerformedAt: string;
    /** Sessions with the exercise; 0 when it has none in the macrocycle of the marks */
    sessions: number;
    /** Best estimated 1RM of the last session that has one; null for body weight exercises */
    lastEstimatedOneRepMax: number | null;
    /** Change in % against the previous session in the same zone and location; null if there is none */
    trend: number | null;
    lastLocationId?: string | null;
    lastLocationName?: string | null;
}

export interface ExerciseProgress {
    exerciseId: string;
    name: string;
    progression: {
        performedAt: string;
        sessionName: string;
        zone: RepZone;
        estimatedOneRepMax: number | null;
        bestWeight: number | null;
        /** The 1RM comes from a long set (reps + RIR over 15) */
        lowPrecision: boolean;
        motivation: number;
        sleep: number;
        doms: number;
        locationId?: string | null;
        locationName?: string | null;
    }[];
    fatigue: { performedAt: string; zone: RepZone; firstToSecond: number; firstToLast: number }[];
    recentSessions: {
        performedAt: string;
        sessionName: string;
        zone: RepZone;
        sets: { order: number; weight: number; repetitions: number; rpe: number; isBodyWeight: boolean; technique: string | null }[];
        locationId?: string | null;
        locationName?: string | null;
    }[];
    locations?: TrainingLocationOption[];
    hasUnassignedLocation?: boolean;
}

/** Read side of the dashboard: projections built from the events of the other modules */
@Service()
export class DashboardApiService {
    private http = inject(HttpClient);
    private baseUrl = `${environment.apiUrl}/dashboard`;

    GetWeightEvolution(): Observable<WeightEvolution> {
        return this.http.get<WeightEvolution>(`${this.baseUrl}/bodymetrics/weight`);
    }

    /** Every measurement of perimeters, from the oldest */
    GetPerimetersEvolution(): Observable<EvolutionPoint[]> {
        return this.http.get<EvolutionPoint[]>(`${this.baseUrl}/bodymetrics/perimeters`);
    }

    /** Every measurement of skinfolds, from the oldest, with the summatory when the six were measured */
    GetSkinFoldsEvolution(): Observable<EvolutionPoint[]> {
        return this.http.get<EvolutionPoint[]>(`${this.baseUrl}/bodymetrics/skinfolds`);
    }

    /** Every direct or AI-estimated body fat measurement, from the oldest */
    GetBodyFatEvolution(): Observable<BodyFatEvolutionPoint[]> {
        return this.http.get<BodyFatEvolutionPoint[]>(`${this.baseUrl}/bodymetrics/body-fat`);
    }

    GetTrainingVolume(): Observable<WeeklyVolume[]> {
        return this.http.get<WeeklyVolume[]>(`${this.baseUrl}/training/volume`);
    }

    /** macrocycleId: only its sessions (null: the whole history) */
    GetTrainingSessions(macrocycleId: string | null = null): Observable<TrainingSessionSummary[]> {
        return this.http.get<TrainingSessionSummary[]>(`${this.baseUrl}/training/sessions`, macrocycleId ? { params: { macrocycleId } } : {});
    }

    /** Distinct locations present in finished sessions (including soft deleted ones that appear in history) */
    GetTrainingLocations(macrocycleId: string | null = null): Observable<DashboardTrainingLocations> {
        return this.http.get<DashboardTrainingLocations>(`${this.baseUrl}/training/locations`, macrocycleId ? { params: { macrocycleId } } : {});
    }

    /**
     * The exercises the user has performed, from the most recently trained
     * @param exercisesMacrocycleId only the exercises performed in this macrocycle (null: all of them)
     * @param marksMacrocycleId sessions, 1RM and trend of this macrocycle only (null: the whole history)
     * @param location marks of a specific location, unassigned only, or all
     */
    GetExercises(exercisesMacrocycleId: string | null, marksMacrocycleId: string | null, location: LocationFilter = 'all'): Observable<ExerciseSummary[]> {
        let params = new HttpParams();
        if (exercisesMacrocycleId) params = params.set('exercisesMacrocycleId', exercisesMacrocycleId);
        if (marksMacrocycleId) params = params.set('marksMacrocycleId', marksMacrocycleId);
        if (location === 'unassigned') params = params.set('unassignedLocation', 'true');
        else if (location !== 'all') params = params.set('locationId', location);
        return this.http.get<ExerciseSummary[]>(`${this.baseUrl}/training/exercises`, { params });
    }

    /**
     * History of one exercise; 404 if the user never performed it
     * @param macrocycleId only the sessions of this macrocycle (null: the whole history); empty lists when it has none
     * @param location only sessions at this location, unassigned only, or all
     */
    GetExerciseProgress(exerciseId: string, macrocycleId: string | null, location: LocationFilter = 'all'): Observable<ExerciseProgress> {
        let params = new HttpParams();
        if (macrocycleId) params = params.set('macrocycleId', macrocycleId);
        if (location === 'unassigned') params = params.set('unassignedLocation', 'true');
        else if (location !== 'all') params = params.set('locationId', location);
        return this.http.get<ExerciseProgress>(`${this.baseUrl}/training/exercises/${exerciseId}`, { params });
    }

    /** Week by week of the FatSecret diary */
    GetNutritionEvolution(): Observable<NutritionEvolution> {
        return this.http.get<NutritionEvolution>(`${this.baseUrl}/nutrition/weekly`);
    }

    /** Week by week of the activities logged outside training */
    GetActivityEvolution(): Observable<ActivityWeek[]> {
        return this.http.get<ActivityWeek[]>(`${this.baseUrl}/activity/weekly`);
    }

    /** Empties the projections of the user and fills them again from the source modules */
    Rebuild(): Observable<void> {
        return this.http.post<void>(`${this.baseUrl}/rebuild`, null);
    }
}
