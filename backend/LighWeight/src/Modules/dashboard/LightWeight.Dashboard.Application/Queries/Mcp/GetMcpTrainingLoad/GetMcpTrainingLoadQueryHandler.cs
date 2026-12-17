using LightWeight.Dashboard.Application.Calculations;
using LightWeight.Dashboard.Application.Calculations.Nutrition;
using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Projections.BodyMetrics;
using LightWeight.Dashboard.Application.Projections.Nutrition;
using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingSessions;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpTrainingLoad;

public sealed class GetMcpTrainingLoadQueryHandler : IQueryHandler<GetMcpTrainingLoadQuery, McpTrainingLoadResponse>
{
    public const int MinWeeks = 1;
    public const int MaxWeeks = 24;

    private readonly ITrainingProjectionStore _training;
    private readonly INutritionProjectionStore _nutrition;
    private readonly IBodyMetricsProjectionStore _bodyMetrics;
    private readonly IClock _clock;

    public GetMcpTrainingLoadQueryHandler
    (
        ITrainingProjectionStore training,
        INutritionProjectionStore nutrition,
        IBodyMetricsProjectionStore bodyMetrics,
        IClock clock
    )
    {
        _training = training;
        _nutrition = nutrition;
        _bodyMetrics = bodyMetrics;
        _clock = clock;
    }

    public async Task<McpTrainingLoadResponse> HandleAsync(GetMcpTrainingLoadQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        int weeks = Math.Clamp(query.Weeks, MinWeeks, MaxWeeks);
        DateTime cutoffUtc = _clock.UtcNow.AddDays(-weeks * 7);

        List<TrainingSessionProjection> sessions = await _training.GetSessionsAsync(query.UserId, ct);
        List<TrainingSetProjection> sets = await _training.GetSetsAsync(query.UserId, ct: ct);

        List<TrainingSessionProjection> macrocycleScoped = query.MacrocycleId is { } macrocycleId
            ? sessions.Where(s => s.MacrocycleId == macrocycleId).ToList()
            : sessions;
        List<TrainingSessionProjection> windowSessions = macrocycleScoped
            .Where(s => s.StartedAt >= cutoffUtc)
            .ToList();

        Dictionary<DateOnly, NutritionDayProjection> days = (await _nutrition.GetDaysAsync(query.UserId, ct))
            .ToDictionary(d => d.Date);
        List<WeeklyAverage> weeklyWeights = days.Count == 0
            ? []
            : WeeklyAverages.Calculate((await _bodyMetrics.GetWeightsAsync(query.UserId, ct)).Select(w => (w.MeasuredAt, w.Weight)));

        SessionNutrition? NutritionOf(TrainingSessionProjection session)
        {
            if (days.Count == 0)
                return null;
            DateOnly day = UserCalendar.Today(session.StartedAt);
            return NutritionCalculations.AroundSession(day, days, NutritionCalculations.BodyWeightAt(weeklyWeights, day));
        }

        List<TrainingSessionSummaryResponse> sessionSummaries = SessionLoad.Calculate(windowSessions, sets)
            .Select(p => new TrainingSessionSummaryResponse
            (
                p.Session.SessionId,
                p.Session.Name,
                p.Session.WeekNumber,
                p.Session.StartedAt,
                p.TotalSets,
                p.AverageRpe,
                p.Session.Motivation,
                p.Session.Sleep,
                p.Session.Doms,
                NutritionOf(p.Session),
                p.Session.LocationId,
                p.Session.LocationName
            ))
            .ToList();

        // Compute weekly volume on full microcycles first so boundary weeks are not truncated,
        // then return only microcycles active within the window
        HashSet<Guid> windowMicrocycles = windowSessions.Select(s => s.MicrocycleId).ToHashSet();
        List<WeeklyVolumePoint> weeklyVolume = WeeklyVolume.Calculate(macrocycleScoped, sets)
            .Where(w => windowMicrocycles.Contains(w.MicrocycleId))
            .ToList();

        return new McpTrainingLoadResponse(weeks, sessionSummaries, weeklyVolume);
    }
}
