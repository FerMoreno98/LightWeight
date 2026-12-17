using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetExercisesProgress;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpStrengthProgress;

/// <summary>
/// Filterable list of exercises with estimated 1RM, trend (%) and available locations for MCP
/// </summary>
/// <param name="Search">Optional case-insensitive substring filter on exercise name</param>
/// <param name="MacrocycleId">Optional macrocycle filter for both exercise list and marks</param>
/// <param name="LocationId">Optional training location filter (ignored when UnassignedLocation is true)</param>
/// <param name="UnassignedLocation">When true, computes marks only from sessions without location</param>
/// <param name="Limit">Maximum exercises returned (clamped to 1..100)</param>
public sealed record GetMcpStrengthProgressQuery
(
    Guid UserId,
    string? Search = null,
    Guid? MacrocycleId = null,
    Guid? LocationId = null,
    bool UnassignedLocation = false,
    int Limit = 30
) : IQuery<McpStrengthProgressResponse>;

public sealed record McpStrengthProgressResponse
(
    int TotalMatchingCount,
    List<ExerciseProgressSummary> Exercises,
    List<TrainingLocationOption> Locations,
    bool HasUnassignedLocation
);
