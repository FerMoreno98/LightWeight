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
