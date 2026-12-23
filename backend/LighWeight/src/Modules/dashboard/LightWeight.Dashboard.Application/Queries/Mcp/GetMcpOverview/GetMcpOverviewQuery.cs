using LightWeight.Dashboard.Application.Queries.Training.GetExerciseProgress;
using LightWeight.Dashboard.Application.Queries.Training.GetExercisesProgress;
using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpOverview;

/// <summary>
/// Bounded cross-domain snapshot for the MCP server (body composition trend, recent nutrition,
/// training load and wellbeing, strength highlights and data coverage).
/// Cycle metadata (macrocycle stage, mesocycle, active week) is composed at the MCP entry layer
/// from Training.Application without coupling Dashboard to Training.
/// </summary>
/// <param name="Weeks">Lookback window in weeks (clamped to 1..24)</param>
/// <param name="ActiveMacrocycleId">Optional active macrocycle used to scope strength highlights</param>
public sealed record GetMcpOverviewQuery
(
    Guid UserId,
    int Weeks = 8,
    Guid? ActiveMacrocycleId = null
) : IQuery<McpOverviewResponse>;

public sealed record McpOverviewResponse
(
    int WindowWeeks,
    McpBodySummary Body,
    McpNutritionSummary Nutrition,
    McpTrainingSummary Training,
    McpStrengthHighlights Strength,
    McpDataCoverage DataCoverage
);

/// <param name="WeeklyWeightChangeKg">Average weekly weight change (kg/week) across the weeks inside the window; null with fewer than 2 weekly averages</param>
/// <param name="WeeklyWeightChangePercent">Average weekly weight change (% of starting weekly weight per week); null with fewer than 2 weekly averages</param>
public sealed record McpBodySummary
(
    decimal? LatestWeeklyWeightKg,
    DateOnly? LatestWeightWeekStart,
    decimal? WeeklyWeightChangeKg,
    decimal? WeeklyWeightChangePercent,
    int WeightWeeksInWindow,
    decimal? LatestWaistCm,
    DateTime? LatestWaistAt,
    decimal? LatestEstimatedBodyFatPercent,
    DateTime? LatestBodyFatAt,
    string? LatestBodyFatSource,
    int? LatestBodyFatReliabilityScore
);

/// <param name="AverageCaloriesInWindow">Average kcal across days with diary logged inside the window</param>
/// <param name="AverageProteinPerKgInWindow">Average weekly protein (g/kg) across weeks in the window that have weight data</param>
public sealed record McpNutritionSummary
(
    decimal? AverageCaloriesAllTime,
    decimal? AverageCaloriesLast28Days,
    decimal? AverageCaloriesInWindow,
    decimal? AverageProteinPerKgInWindow,
    int DaysLoggedInWindow
);

public sealed record McpTrainingSummary
(
    int SessionsInWindow,
    decimal? AverageSetsPerSession,
    decimal? AverageRpe,
    decimal? AverageMotivation,
    decimal? AverageSleep,
    decimal? AverageDoms,
    List<TrainingLocationOption> Locations,
    bool HasUnassignedLocation
);

/// <param name="Improving">Top exercises with positive 1RM trend (%)</param>
/// <param name="NeedsAttention">Exercises with flat or negative 1RM trend (%)</param>
public sealed record McpStrengthHighlights
(
    List<ExerciseProgressSummary> Improving,
    List<ExerciseProgressSummary> NeedsAttention
);

public sealed record McpDataCoverage
(
    DateTime? FirstWeightAt,
    DateTime? LastWeightAt,
    DateTime? FirstSessionAt,
    DateTime? LastSessionAt,
    DateOnly? FirstNutritionDay,
    DateOnly? LastNutritionDay
);
