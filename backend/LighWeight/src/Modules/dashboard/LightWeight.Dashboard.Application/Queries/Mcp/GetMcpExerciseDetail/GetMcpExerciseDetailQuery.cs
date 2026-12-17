using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpExerciseDetail;

/// <summary>
/// Bounded history of a single exercise for MCP: 1RM progression (with LowPrecision flag),
/// intra-session fatigue by rep zone and recent sessions with sets. Null when never performed
/// </summary>
/// <param name="Weeks">Optional lookback window in weeks (clamped to 1..52 when provided; null = whole scope, still capped to latest points)</param>
/// <param name="MacrocycleId">Optional macrocycle filter</param>
/// <param name="LocationId">Optional location filter (ignored when UnassignedLocation is true)</param>
/// <param name="UnassignedLocation">When true, keeps only sessions without location</param>
/// <param name="RecentSessionsLimit">Maximum recent sessions with full sets returned (clamped to 1..15)</param>
public sealed record GetMcpExerciseDetailQuery
(
    Guid UserId,
    Guid ExerciseId,
    int? Weeks = 16,
    Guid? MacrocycleId = null,
    Guid? LocationId = null,
    bool UnassignedLocation = false,
    int RecentSessionsLimit = 8
) : IQuery<McpExerciseDetailResponse?>;

public sealed record McpExerciseDetailResponse
(
    Guid ExerciseId,
    string Name,
    int? WindowWeeks,
    decimal? Trend,
    List<ProgressionPoint> Progression,
    List<FatigueResponse> Fatigue,
    List<RecentSession> RecentSessions,
    List<TrainingLocationOption> Locations,
    bool HasUnassignedLocation
);
