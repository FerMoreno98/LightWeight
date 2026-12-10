using LightWeight.BodyMetrics.Domain.Aggregates;

namespace LightWeight.BodyMetrics.Application.Queries.Photos;

/// <summary>
/// Pure helper that groups progress photos by UTC calendar date (check-ins) and matches each date
/// to the closest <see cref="WeightMeasurement"/> within ±7 days.
/// </summary>
internal static class NearestWeightMatcher
{
    /// <summary>Maximum distance in calendar days to associate a body weight with a photo check-in</summary>
    public const int MaxDistanceDays = 7;

    /// <summary>Computes the inclusive UTC timestamp range needed to match weights for a set of check-in dates</summary>
    public static (DateTime FromUtc, DateTime ToUtc) GetWeightQueryRange(IReadOnlyCollection<DateOnly> dates)
    {
        DateOnly minDate = dates.Min();
        DateOnly maxDate = dates.Max();

        DateTime fromUtc = minDate.AddDays(-MaxDistanceDays).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        DateTime toUtc = maxDate.AddDays(MaxDistanceDays + 1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddTicks(-1);
        return (fromUtc, toUtc);
    }

    /// <summary>
    /// Groups photos by UTC calendar date (newest first; poses ordered Front → Side → Back inside each day)
    /// and attaches the closest body weight within ±7 days.
    /// </summary>
    public static List<PhotoCheckInResponse> GroupByCheckIn(
        IReadOnlyList<ProgressPhoto> photos,
        IReadOnlyList<WeightMeasurement> weights)
    {
        return photos
            .GroupBy(p => DateOnly.FromDateTime(p.TakenAt))
            .OrderByDescending(g => g.Key)
            .Select(g => new PhotoCheckInResponse(
                g.Key,
                g.OrderBy(p => p.Pose)
                 .ThenByDescending(p => p.TakenAt)
                 .Select(p => new PhotoItemResponse(p.Id, p.TakenAt, p.Pose, p.ThumbSize, p.ViewSize, p.UploadedAt))
                 .ToList(),
                FindNearest(g.Key, weights)))
            .ToList();
    }

    /// <summary>
    /// Finds the closest weight within ±<see cref="MaxDistanceDays"/> calendar days of <paramref name="sessionDate"/>.
    /// Tie-breaking: exact day prefers latest measurement of that day; symmetric ±k day ties prefer the earlier date (-k).
    /// </summary>
    public static NearestWeightResponse? FindNearest(DateOnly sessionDate, IReadOnlyList<WeightMeasurement> weights)
    {
        WeightMeasurement? best = null;
        int bestAbsDiff = int.MaxValue;
        int bestSignedDiff = int.MaxValue;

        foreach (WeightMeasurement weight in weights)
        {
            DateOnly weightDate = DateOnly.FromDateTime(weight.MeasuredAt);
            int signedDiff = weightDate.DayNumber - sessionDate.DayNumber;
            int absDiff = Math.Abs(signedDiff);

            if (absDiff > MaxDistanceDays)
                continue;

            if (best is null || IsBetterCandidate(weight, absDiff, signedDiff, best, bestAbsDiff, bestSignedDiff))
            {
                best = weight;
                bestAbsDiff = absDiff;
                bestSignedDiff = signedDiff;
            }
        }

        return best is null
            ? null
            : new NearestWeightResponse(best.Weight, best.MeasuredAt, bestAbsDiff == 0);
    }

    private static bool IsBetterCandidate(
        WeightMeasurement candidate,
        int candidateAbsDiff,
        int candidateSignedDiff,
        WeightMeasurement currentBest,
        int currentBestAbsDiff,
        int currentBestSignedDiff)
    {
        if (candidateAbsDiff != currentBestAbsDiff)
            return candidateAbsDiff < currentBestAbsDiff;

        // Same day: prefer the latest reading of that day
        if (candidateAbsDiff == 0)
            return candidate.MeasuredAt > currentBest.MeasuredAt;

        // Symmetric tie (-k vs +k): prefer the earlier measurement (before the photo)
        if (candidateSignedDiff != currentBestSignedDiff)
            return candidateSignedDiff < currentBestSignedDiff;

        // Same offset day: on an earlier day (-k) prefer latest timestamp (closer to session);
        // on a later day (+k) prefer earliest timestamp (closer to session)
        return candidateSignedDiff < 0
            ? candidate.MeasuredAt > currentBest.MeasuredAt
            : candidate.MeasuredAt < currentBest.MeasuredAt;
    }
}
