using LightWeight.Dashboard.Application.Calculations.Training;
using LightWeight.Dashboard.Application.Queries.Training.GetTrainingSessions;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpTrainingLoad;

/// <summary>
/// Bounded training load, wellbeing, peri-workout nutrition and weekly muscle volume for MCP
/// </summary>
/// <param name="Weeks">Lookback window in weeks (clamped to 1..24)</param>
/// <param name="MacrocycleId">Optional macrocycle filter</param>
public sealed record GetMcpTrainingLoadQuery
(
    Guid UserId,
    int Weeks = 8,
    Guid? MacrocycleId = null
) : IQuery<McpTrainingLoadResponse>;

public sealed record McpTrainingLoadResponse
(
    int WindowWeeks,
    List<TrainingSessionSummaryResponse> Sessions,
    List<WeeklyVolumePoint> WeeklyVolume
);
