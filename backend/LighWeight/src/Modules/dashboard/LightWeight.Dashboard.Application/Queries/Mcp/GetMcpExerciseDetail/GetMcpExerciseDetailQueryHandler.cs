using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpExerciseDetail;

public sealed class GetMcpExerciseDetailQueryHandler : IQueryHandler<GetMcpExerciseDetailQuery, McpExerciseDetailResponse?>
{
    public const int MinWeeks = 1;
    public const int MaxWeeks = 52;
    public const int MinRecentSessions = 1;
    public const int MaxRecentSessions = 15;
    public const int MaxHistoryPoints = 30;

    private readonly ITrainingProjectionStore _store;
    private readonly IClock _clock;

    public GetMcpExerciseDetailQueryHandler(ITrainingProjectionStore store, IClock clock)
    {
        _store = store;
        _clock = clock;
    }

    public async Task<McpExerciseDetailResponse?> HandleAsync(GetMcpExerciseDetailQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty || query.ExerciseId == Guid.Empty)
            throw new ArgumentException("The user and the exercise are required", nameof(query));

        int? windowWeeks = query.Weeks is { } w ? Math.Clamp(w, MinWeeks, MaxWeeks) : null;
        int recentLimit = Math.Clamp(query.RecentSessionsLimit, MinRecentSessions, MaxRecentSessions);

        List<TrainingSetProjection> sets = await _store.GetSetsAsync(query.UserId, query.ExerciseId, ct);
        if (sets.Count == 0)
            return null;

        List<TrainingSessionProjection> sessions = await _store.GetSessionsAsync(query.UserId, ct);
        List<ExerciseInSession> wholeHistory = ExerciseHistory.Build(sessions, sets);
        if (wholeHistory.Count == 0)
            return null;

        List<ExerciseInSession> macrocycleScoped = ExerciseHistory.InMacrocycle(wholeHistory, query.MacrocycleId);
        List<TrainingLocationOption> locations = macrocycleScoped
            .Where(e => e.Session.LocationId is not null)
            .GroupBy(e => e.Session.LocationId!.Value)
            .Select(g => new TrainingLocationOption(g.Key, g.Last().Session.LocationName ?? ""))
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        bool hasUnassigned = macrocycleScoped.Any(e => e.Session.LocationId is null);

        List<ExerciseInSession> locationScoped = ExerciseHistory.InLocation(macrocycleScoped, query.LocationId, query.UnassignedLocation);
        List<ExerciseInSession> history = windowWeeks is { } clampedWeeks
            ? locationScoped.Where(e => e.Session.StartedAt >= _clock.UtcNow.AddDays(-clampedWeeks * 7)).ToList()
            : locationScoped;

        List<ProgressionPoint> progression = history
            .Where(e => e.Best is not null || e.BestWeight is not null)
            .Select(e => new ProgressionPoint
            (
                e.Session.StartedAt,
                e.Session.Name,
                e.Zone.ToString(),
                e.Best?.Value,
                e.BestWeight,
                e.Best?.LowPrecision ?? false,
                e.Session.Motivation,
                e.Session.Sleep,
                e.Session.Doms,
                e.Session.LocationId,
                e.Session.LocationName
            ))
            .TakeLast(MaxHistoryPoints)
            .ToList();

        List<FatigueResponse> fatigue = history
            .Select(SetFatigue.Of)
            .Where(f => f is not null)
            .Select(f => new FatigueResponse(f!.PerformedAt, f.Zone.ToString(), f.FirstToSecond, f.FirstToLast))
            .TakeLast(MaxHistoryPoints)
            .ToList();

        List<RecentSession> recentSessions = history
            .AsEnumerable()
            .Reverse()
            .Take(recentLimit)
            .Select(e => new RecentSession
            (
                e.Session.StartedAt,
                e.Session.Name,
                e.Zone.ToString(),
                e.Sets.Select((s, i) => new RecentSet(i + 1, s.Weight, s.Repetitions, s.Rpe, s.IsBodyWeight, s.Technique)).ToList(),
                e.Session.LocationId,
                e.Session.LocationName
            ))
            .ToList();

        return new McpExerciseDetailResponse
        (
            query.ExerciseId,
            wholeHistory[^1].ExerciseName,
            windowWeeks,
            ExerciseHistory.Trend(history),
            progression,
            fatigue,
            recentSessions,
            locations,
            hasUnassigned
        );
    }
}
