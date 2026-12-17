using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Projections.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetExercisesProgress;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpStrengthProgress;

public sealed class GetMcpStrengthProgressQueryHandler : IQueryHandler<GetMcpStrengthProgressQuery, McpStrengthProgressResponse>
{
    public const int MinLimit = 1;
    public const int MaxLimit = 100;

    private readonly ITrainingProjectionStore _store;

    public GetMcpStrengthProgressQueryHandler(ITrainingProjectionStore store)
        => _store = store;

    public async Task<McpStrengthProgressResponse> HandleAsync(GetMcpStrengthProgressQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        int limit = Math.Clamp(query.Limit, MinLimit, MaxLimit);
        string? search = string.IsNullOrWhiteSpace(query.Search) ? null : query.Search.Trim();

        List<TrainingSessionProjection> sessions = await _store.GetSessionsAsync(query.UserId, ct);
        List<TrainingSetProjection> sets = await _store.GetSetsAsync(query.UserId, ct: ct);

        List<TrainingSessionProjection> scopedSessions = query.MacrocycleId is { } macrocycleId
            ? sessions.Where(s => s.MacrocycleId == macrocycleId).ToList()
            : sessions;
        List<TrainingLocationOption> locations = scopedSessions
            .Where(s => s.LocationId is not null)
            .GroupBy(s => s.LocationId!.Value)
            .Select(g => new TrainingLocationOption(g.Key, g.Last().LocationName ?? ""))
            .OrderBy(l => l.Name, StringComparer.OrdinalIgnoreCase)
            .ToList();
        bool hasUnassigned = scopedSessions.Any(s => s.LocationId is null);

        List<ExerciseProgressSummary> matching = ExerciseHistory.Build(sessions, sets)
            .GroupBy(e => e.ExerciseId)
            .Where(exercise => query.MacrocycleId is not { } macroId
                || exercise.Any(e => e.Session.MacrocycleId == macroId))
            .Select(exercise =>
            {
                ExerciseInSession last = exercise.Last();
                List<ExerciseInSession> marks = ExerciseHistory.InLocation(
                    ExerciseHistory.InMacrocycle(exercise, query.MacrocycleId),
                    query.LocationId,
                    query.UnassignedLocation);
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
            .Where(e => search is null || e.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(e => e.LastPerformedAt)
            .ToList();

        return new McpStrengthProgressResponse
        (
            matching.Count,
            matching.Take(limit).ToList(),
            locations,
            hasUnassigned
        );
    }
}
