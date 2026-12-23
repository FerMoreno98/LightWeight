using LightWeight.Dashboard.Application.Calculations;
using LightWeight.Dashboard.Application.Calculations.Nutrition;
using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Projections.BodyMetrics;
using LightWeight.Dashboard.Application.Projections.Nutrition;
using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.Dashboard.Application.Projections.UserProfile;
using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetExercisesProgress;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpOverview;

public sealed class GetMcpOverviewQueryHandler : IQueryHandler<GetMcpOverviewQuery, McpOverviewResponse>
{
    public const int MinWeeks = 1;
    public const int MaxWeeks = 24;
    private const int HighlightsLimit = 5;

    private readonly IBodyMetricsProjectionStore _bodyMetrics;
    private readonly ITrainingProjectionStore _training;
    private readonly INutritionProjectionStore _nutrition;
    private readonly IUserProfileProjectionStore _profiles;
    private readonly IClock _clock;

    public GetMcpOverviewQueryHandler
    (
        IBodyMetricsProjectionStore bodyMetrics,
        ITrainingProjectionStore training,
        INutritionProjectionStore nutrition,
        IUserProfileProjectionStore profiles,
        IClock clock
    )
    {
        _bodyMetrics = bodyMetrics;
        _training = training;
        _nutrition = nutrition;
        _profiles = profiles;
        _clock = clock;
    }

    public async Task<McpOverviewResponse> HandleAsync(GetMcpOverviewQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        int weeks = Math.Clamp(query.Weeks, MinWeeks, MaxWeeks);
        DateTime now = _clock.UtcNow;
        DateTime cutoffUtc = now.AddDays(-weeks * 7);
        DateTime cutoffWeekStartUtc = WeeklyAverages.WeekStartOf(cutoffUtc);
        DateOnly today = UserCalendar.Today(now);
        DateOnly cutoffDay = today.AddDays(-(weeks * 7) + 1);
        DateOnly cutoffNutritionWeek = NutritionCalculations.WeekStartOf(cutoffDay);

        List<WeightProjection> weights = await _bodyMetrics.GetWeightsAsync(query.UserId, ct);
        List<PerimetersProjection> perimeters = await _bodyMetrics.GetPerimetersAsync(query.UserId, ct);
        List<SkinFoldsProjection> skinFolds = await _bodyMetrics.GetSkinFoldsAsync(query.UserId, ct);
        List<BodyFatProjection> bodyFat = await _bodyMetrics.GetBodyFatAsync(query.UserId, ct);
        string? sex = await _profiles.GetSexAsync(query.UserId, ct);
        List<NutritionDayProjection> nutritionDays = await _nutrition.GetDaysAsync(query.UserId, ct);
        List<TrainingSessionProjection> sessions = await _training.GetSessionsAsync(query.UserId, ct);
        List<TrainingSetProjection> sets = await _training.GetSetsAsync(query.UserId, ct: ct);

        List<WeeklyAverage> weeklyWeights = WeeklyAverages.Calculate(weights.Select(w => (w.MeasuredAt, w.Weight)));

        McpBodySummary body = BuildBodySummary(weeklyWeights, cutoffWeekStartUtc, perimeters, skinFolds, bodyFat, sex);
        McpNutritionSummary nutrition = BuildNutritionSummary(nutritionDays, weeklyWeights, today, cutoffDay, cutoffNutritionWeek);
        McpTrainingSummary training = BuildTrainingSummary(sessions, sets, cutoffUtc);
        McpStrengthHighlights strength = BuildStrengthHighlights(sessions, sets, query.ActiveMacrocycleId);
        McpDataCoverage coverage = new
        (
            weights.Count > 0 ? weights[0].MeasuredAt : null,
            weights.Count > 0 ? weights[^1].MeasuredAt : null,
            sessions.Count > 0 ? sessions[0].StartedAt : null,
            sessions.Count > 0 ? sessions[^1].StartedAt : null,
            nutritionDays.Count > 0 ? nutritionDays[0].Date : null,
            nutritionDays.Count > 0 ? nutritionDays[^1].Date : null
        );

        return new McpOverviewResponse(weeks, body, nutrition, training, strength, coverage);
    }

    private static McpBodySummary BuildBodySummary
    (
        List<WeeklyAverage> weeklyWeights,
        DateTime cutoffWeekStartUtc,
        List<PerimetersProjection> perimeters,
        List<SkinFoldsProjection> skinFolds,
        List<BodyFatProjection> bodyFat,
        string? sex
    )
    {
        List<WeeklyAverage> windowWeeks = weeklyWeights.Where(w => w.WeekStart >= cutoffWeekStartUtc).ToList();
        WeeklyAverage? latestWeek = weeklyWeights.Count > 0 ? weeklyWeights[^1] : null;

        decimal? weeklyChangeKg = null;
        decimal? weeklyChangePercent = null;
        if (windowWeeks.Count >= 2)
        {
            WeeklyAverage first = windowWeeks[0];
            WeeklyAverage last = windowWeeks[^1];
            decimal elapsedWeeks = (decimal)(last.WeekStart - first.WeekStart).TotalDays / 7m;
            if (elapsedWeeks > 0)
            {
                decimal rate = (last.Average - first.Average) / elapsedWeeks;
                weeklyChangeKg = Round(rate, 2);
                if (first.Average > 0)
                    weeklyChangePercent = Round(rate / first.Average * 100m, 2);
            }
        }

        PerimetersProjection? latestWaist = perimeters.LastOrDefault(p => p.Waist is not null);
        (decimal? FatPercent, DateTime? MeasuredAt, string? Source, int? ReliabilityScore) latestFat =
            PickLatestBodyFat(skinFolds, bodyFat, sex);

        return new McpBodySummary
        (
            latestWeek?.Average,
            latestWeek is null ? null : DateOnly.FromDateTime(latestWeek.WeekStart),
            weeklyChangeKg,
            weeklyChangePercent,
            windowWeeks.Count,
            latestWaist?.Waist,
            latestWaist?.MeasuredAt,
            latestFat.FatPercent,
            latestFat.MeasuredAt,
            latestFat.Source,
            latestFat.ReliabilityScore
        );
    }

    private static (decimal? FatPercent, DateTime? MeasuredAt, string? Source, int? ReliabilityScore) PickLatestBodyFat
    (
        List<SkinFoldsProjection> skinFolds,
        List<BodyFatProjection> bodyFat,
        string? sex
    )
    {
        (decimal? FatPercent, DateTime? MeasuredAt) latestSkinFold = skinFolds
            .Select(s => (FatPercent: BodyFat.EstimatePercentage(s.Summatory, sex), MeasuredAt: (DateTime?)s.MeasuredAt))
            .LastOrDefault(x => x.FatPercent is not null);

        BodyFatProjection? latestDirect = bodyFat.Count > 0 ? bodyFat[^1] : null;

        if (latestSkinFold.FatPercent is null && latestDirect is null)
            return (null, null, null, null);

        if (latestSkinFold.FatPercent is null)
            return (latestDirect!.Percentage, latestDirect.MeasuredAt, latestDirect.Source, latestDirect.ReliabilityScore);

        if (latestDirect is null)
            return (latestSkinFold.FatPercent, latestSkinFold.MeasuredAt, "SkinFolds", null);

        // Pick whichever is more recent; on an exact timestamp tie, skinfolds take precedence
        return latestDirect.MeasuredAt > latestSkinFold.MeasuredAt
            ? (latestDirect.Percentage, latestDirect.MeasuredAt, latestDirect.Source, latestDirect.ReliabilityScore)
            : (latestSkinFold.FatPercent, latestSkinFold.MeasuredAt, "SkinFolds", null);
    }

    private static McpNutritionSummary BuildNutritionSummary
    (
        List<NutritionDayProjection> days,
        List<WeeklyAverage> weeklyWeights,
        DateOnly today,
        DateOnly cutoffDay,
        DateOnly cutoffNutritionWeek
    )
    {
        List<NutritionDayProjection> windowDays = days.Where(d => d.Date >= cutoffDay && d.Date <= today).ToList();
        decimal? windowCalories = windowDays.Count == 0 ? null : Round(windowDays.Average(d => d.Calories), 0);

        List<decimal> windowProteinPerKg = NutritionCalculations.Weeks(days, weeklyWeights)
            .Where(w => w.WeekStart >= cutoffNutritionWeek && w.ProteinPerKg is not null)
            .Select(w => w.ProteinPerKg!.Value)
            .ToList();
        decimal? avgProteinPerKg = windowProteinPerKg.Count == 0 ? null : Round(windowProteinPerKg.Average(), 2);

        return new McpNutritionSummary
        (
            NutritionCalculations.AverageCalories(days),
            NutritionCalculations.RecentCalories(days, today),
            windowCalories,
            avgProteinPerKg,
            windowDays.Count
        );
    }

    private static McpTrainingSummary BuildTrainingSummary
    (
        List<TrainingSessionProjection> sessions,
        List<TrainingSetProjection> sets,
        DateTime cutoffUtc
    )
    {
        List<TrainingSessionProjection> windowSessions = sessions.Where(s => s.StartedAt >= cutoffUtc).ToList();
        List<SessionLoadPoint> loads = SessionLoad.Calculate(windowSessions, sets);

        decimal? avgSets = loads.Count == 0 ? null : Round((decimal)loads.Average(l => l.TotalSets), 1);
        List<decimal> rpes = loads.Where(l => l.AverageRpe is not null).Select(l => l.AverageRpe!.Value).ToList();
        decimal? avgRpe = rpes.Count == 0 ? null : Round(rpes.Average(), 2);

        decimal? avgMotivation = windowSessions.Count == 0 ? null : Round((decimal)windowSessions.Average(s => s.Motivation), 1);
        decimal? avgSleep = windowSessions.Count == 0 ? null : Round((decimal)windowSessions.Average(s => s.Sleep), 1);
        decimal? avgDoms = windowSessions.Count == 0 ? null : Round((decimal)windowSessions.Average(s => s.Doms), 1);

        List<TrainingLocationOption> locations = sessions
            .Where(s => s.LocationId is not null)
            .GroupBy(s => s.LocationId!.Value)
            .Select(g => new TrainingLocationOption(g.Key, g.Last().LocationName ?? ""))
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        bool hasUnassigned = sessions.Any(s => s.LocationId is null);

        return new McpTrainingSummary
        (
            windowSessions.Count,
            avgSets,
            avgRpe,
            avgMotivation,
            avgSleep,
            avgDoms,
            locations,
            hasUnassigned
        );
    }

    private static McpStrengthHighlights BuildStrengthHighlights
    (
        List<TrainingSessionProjection> sessions,
        List<TrainingSetProjection> sets,
        Guid? activeMacrocycleId
    )
    {
        List<ExerciseProgressSummary> summaries = ExerciseHistory.Build(sessions, sets)
            .GroupBy(e => e.ExerciseId)
            .Where(exercise => activeMacrocycleId is not { } macrocycleId
                || exercise.Any(e => e.Session.MacrocycleId == macrocycleId))
            .Select(exercise =>
            {
                ExerciseInSession last = exercise.Last();
                List<ExerciseInSession> marks = ExerciseHistory.InMacrocycle(exercise, activeMacrocycleId);
                ExerciseInSession? lastWithBest = marks.LastOrDefault(e => e.Best is not null);
                return new ExerciseProgressSummary
                (
                    exercise.Key,
                    last.ExerciseName,
                    last.Session.StartedAt,
                    marks.Count,
                    lastWithBest?.Best!.Value,
                    ExerciseHistory.Trend(marks),
                    lastWithBest?.Session.LocationId,
                    lastWithBest?.Session.LocationName
                );
            })
            .Where(s => s.Trend is not null)
            .ToList();

        List<ExerciseProgressSummary> improving = summaries
            .Where(s => s.Trend > 0)
            .OrderByDescending(s => s.Trend)
            .ThenByDescending(s => s.LastPerformedAt)
            .Take(HighlightsLimit)
            .ToList();

        List<ExerciseProgressSummary> needsAttention = summaries
            .Where(s => s.Trend <= 0)
            .OrderBy(s => s.Trend)
            .ThenByDescending(s => s.LastPerformedAt)
            .Take(HighlightsLimit)
            .ToList();

        return new McpStrengthHighlights(improving, needsAttention);
    }

    private static decimal Round(decimal value, int decimals)
        => Math.Round(value, decimals, MidpointRounding.AwayFromZero);
}
