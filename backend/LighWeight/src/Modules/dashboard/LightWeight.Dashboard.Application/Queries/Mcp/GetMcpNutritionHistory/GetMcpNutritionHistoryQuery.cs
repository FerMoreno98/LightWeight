using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpNutritionHistory;

/// <summary>
/// Bounded weekly nutrition history for MCP, paired with the actual weekly body weight average
/// of each week (null when no weigh-in was logged that week). The logged activities come apart: their kcal are
/// approximate and are never subtracted from the eaten ones
/// </summary>
/// <param name="Weeks">Lookback window in weeks (clamped to 1..52)</param>
public sealed record GetMcpNutritionHistoryQuery(Guid UserId, int Weeks = 12) : IQuery<McpNutritionHistoryResponse>;

public sealed record McpNutritionHistoryResponse
(
    int WindowWeeks,
    decimal? AverageCaloriesAllTime,
    decimal? AverageCaloriesLast28Days,
    List<McpNutritionWeek> Weeks,
    List<McpActivityWeek> ActivityWeeks
);

/// <summary>Activities logged by the user in a week, outside training. A week without any is not in the list</summary>
/// <param name="ApproximateCalories">Total kcal of the week, estimated by the user</param>
/// <param name="Times">Times the user did any activity</param>
/// <param name="ActiveDays">Days with some activity (1..7)</param>
public sealed record McpActivityWeek(DateOnly WeekStart, int ApproximateCalories, int Times, int ActiveDays);

/// <param name="WeekStart">Monday of the week (user calendar day)</param>
/// <param name="Calories">Average kcal across DaysLogged days (not the full 7 days if incomplete)</param>
/// <param name="DaysLogged">Days in the week with diary entries (1..7)</param>
/// <param name="ProteinPerKg">Average protein (g/kg) using that week's body weight or the closest earlier weekly average</param>
/// <param name="WeeklyWeightKg">Actual weekly average body weight (kg) recorded in that ISO week; null if no weigh-ins that week</param>
public sealed record McpNutritionWeek
(
    DateOnly WeekStart,
    decimal Calories,
    int DaysLogged,
    decimal? ProteinPerKg,
    decimal? WeeklyWeightKg
);
