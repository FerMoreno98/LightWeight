import { PhotoPose } from '../../data/progress-photos-api.service';

export interface PoseOption {
    readonly key: PhotoPose;
    readonly label: string;
}

export const PHOTO_POSES: readonly PoseOption[] = [
    { key: 'front', label: 'Frontal' },
    { key: 'side', label: 'Lateral' },
    { key: 'back', label: 'Espalda' },
];

const POSE_LABEL_MAP: Record<PhotoPose, string> = {
    front: 'Frontal',
    side: 'Lateral',
    back: 'Espalda',
};

const CHECKIN_DATE_FORMATTER = new Intl.DateTimeFormat('es-ES', {
    weekday: 'long',
    day: 'numeric',
    month: 'short',
    year: 'numeric',
    timeZone: 'UTC',
});

const SHORT_DAY_FORMATTER = new Intl.DateTimeFormat('es-ES', {
    day: 'numeric',
    month: 'short',
    timeZone: 'UTC',
});

const WEIGHT_FORMATTER = new Intl.NumberFormat('es-ES', {
    minimumFractionDigits: 1,
    maximumFractionDigits: 1,
});

export interface NearestWaist {
    waist: number;
    measuredAt: string;
    isExactDay: boolean;
}

export interface PerimeterLikePoint {
    measuredAt: string;
    [field: string]: number | string | null | undefined;
}

const MS_PER_DAY = 24 * 60 * 60 * 1000;
const NEAREST_MEASUREMENT_WINDOW_DAYS = 7;

export function poseLabel(pose: PhotoPose): string {
    return POSE_LABEL_MAP[pose];
}

/** Local calendar date formatted as YYYY-MM-DD (used as default and max value for date inputs) */
export function todayLocalYmd(now = new Date()): string {
    const year = now.getFullYear();
    const month = String(now.getMonth() + 1).padStart(2, '0');
    const day = String(now.getDate()).padStart(2, '0');
    return `${year}-${month}-${day}`;
}

/** Formats a check-in YYYY-MM-DD date in Spanish (UTC-safe so it never shifts day) */
export function formatCheckInDate(dateYmd: string): string {
    const parsed = new Date(`${dateYmd}T12:00:00Z`);
    if (Number.isNaN(parsed.getTime())) {
        return dateYmd;
    }
    return CHECKIN_DATE_FORMATTER.format(parsed);
}

export function formatShortUtcDay(isoTimestamp: string): string {
    const parsed = new Date(isoTimestamp);
    if (Number.isNaN(parsed.getTime())) {
        return '';
    }
    return SHORT_DAY_FORMATTER.format(parsed);
}

export function formatWeightKg(weight: number): string {
    return `${WEIGHT_FORMATTER.format(weight)} kg`;
}

export function formatWaistCm(waist: number): string {
    return `${WEIGHT_FORMATTER.format(waist)} cm`;
}

export function formatSignedDelta(delta: number, unit: string): string {
    const rounded = Math.round(delta * 10) / 10;
    const sign = rounded > 0 ? '+' : rounded < 0 ? '−' : '';
    return `${sign}${WEIGHT_FORMATTER.format(Math.abs(rounded))} ${unit}`;
}

/** Whole calendar days between two YYYY-MM-DD UTC dates (positive when second > first) */
export function daysBetweenYmd(firstYmd: string, secondYmd: string): number {
    const a = Date.parse(`${firstYmd}T00:00:00Z`);
    const b = Date.parse(`${secondYmd}T00:00:00Z`);
    if (Number.isNaN(a) || Number.isNaN(b)) {
        return 0;
    }
    return Math.round((b - a) / MS_PER_DAY);
}

export function formatElapsedDays(days: number): string {
    const abs = Math.abs(days);
    if (abs === 0) return 'Mismo día';
    if (abs === 1) return '1 día';
    if (abs < 21) return `${abs} días`;
    const weeks = Math.round(abs / 7);
    return `${abs} días (~${weeks} sem)`;
}

/**
 * Finds the waist perimeter measurement closest to a check-in date within a ±7-day window
 * (mirroring backend NearestWeightMatcher: prefers exact calendar day, then smallest day distance, then latest).
 */
export function findNearestWaist(
    dateYmd: string,
    perimeters: readonly PerimeterLikePoint[],
    windowDays = NEAREST_MEASUREMENT_WINDOW_DAYS
): NearestWaist | null {
    const targetMs = Date.parse(`${dateYmd}T00:00:00Z`);
    if (Number.isNaN(targetMs) || perimeters.length === 0) {
        return null;
    }

    let best: { waist: number; measuredAt: string; dayDistance: number; timestamp: number } | null = null;

    for (const point of perimeters) {
        const rawWaist = point['waist'];
        if (typeof rawWaist !== 'number' || !Number.isFinite(rawWaist)) {
            continue;
        }
        const pointDayYmd = point.measuredAt.slice(0, 10);
        const pointDayMs = Date.parse(`${pointDayYmd}T00:00:00Z`);
        const timestamp = Date.parse(point.measuredAt);
        if (Number.isNaN(pointDayMs) || Number.isNaN(timestamp)) {
            continue;
        }

        const dayDistance = Math.abs(Math.round((pointDayMs - targetMs) / MS_PER_DAY));
        if (dayDistance > windowDays) {
            continue;
        }

        if (
            !best ||
            dayDistance < best.dayDistance ||
            (dayDistance === best.dayDistance && timestamp > best.timestamp)
        ) {
            best = { waist: rawWaist, measuredAt: point.measuredAt, dayDistance, timestamp };
        }
    }

    if (!best) {
        return null;
    }

    return {
        waist: best.waist,
        measuredAt: best.measuredAt,
        isExactDay: best.dayDistance === 0,
    };
}

/** Extracts YYYY-MM-DD from an ISO timestamp in UTC (matching backend check-in date grouping) */
export function isoToUtcYmd(isoTimestamp: string): string {
    return isoTimestamp.slice(0, 10);
}

/**
 * Converts a YYYY-MM-DD date chosen in a date picker into a valid UTC ISO-8601 timestamp
 * that is never in the future (respecting backend MeasurementRules) and stays on the same UTC date.
 */
export function buildTakenAtUtc(dateYmd: string, now = new Date()): string {
    const noonUtc = new Date(`${dateYmd}T12:00:00.000Z`);
    if (Number.isNaN(noonUtc.getTime())) {
        return now.toISOString();
    }
    if (noonUtc.getTime() <= now.getTime()) {
        return noonUtc.toISOString();
    }
    // Chosen date is today (before 12:00 UTC) or slightly ahead of UTC midnight -> clamp to now
    return now.toISOString();
}
