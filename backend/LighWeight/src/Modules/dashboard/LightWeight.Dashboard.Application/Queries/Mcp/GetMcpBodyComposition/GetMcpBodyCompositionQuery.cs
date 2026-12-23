using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetBodyFatEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetPerimetersEvolution;
using LightWeight.Dashboard.Application.Queries.BodyMetrics.GetSkinFoldsEvolution;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpBodyComposition;

/// <summary>
/// Bounded body composition history for MCP: weekly body weight averages with week-over-week deltas,
/// plus perimeter, skinfold (with Yuhasz body fat %) and direct/estimated body fat measurements inside the lookback window
/// </summary>
/// <param name="Weeks">Lookback window in weeks (clamped to 1..52)</param>
public sealed record GetMcpBodyCompositionQuery(Guid UserId, int Weeks = 12) : IQuery<McpBodyCompositionResponse>;

public sealed record McpBodyCompositionResponse
(
    int WindowWeeks,
    List<McpWeeklyWeightPoint> WeeklyWeights,
    List<PerimetersPoint> Perimeters,
    List<SkinFoldsPoint> SkinFolds,
    List<BodyFatPoint> BodyFat
);

/// <param name="WeekStart">Monday of the ISO week</param>
/// <param name="AverageKg">Average body weight (kg) of the weigh-ins in that week</param>
/// <param name="WeighInsCount">Number of weigh-ins that make up the weekly average</param>
/// <param name="DeltaFromPreviousWeekKg">Change (kg) vs the immediately previous recorded week; null for the first week</param>
public sealed record McpWeeklyWeightPoint
(
    DateOnly WeekStart,
    decimal AverageKg,
    int WeighInsCount,
    decimal? DeltaFromPreviousWeekKg
);
