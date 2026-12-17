using LightWeight.shared.Mediator;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpNutritionHistory;

/// <summary>
/// Bounded weekly nutrition history for MCP, paired with the actual weekly body weight average
/// of each week (null when no weigh-in was logged that week)
/// </summary>
/// <param name="Weeks">Lookback window in weeks (clamped to 1..52)</param>
public sealed record GetMcpNutritionHistoryQuery(Guid UserId, int Weeks = 12) : IQuery<McpNutritionHistoryResponse>;

public sealed record McpNutritionHistoryResponse
(
    int WindowWeeks,
    decimal? AverageCaloriesAllTime,
    decimal? AverageCaloriesLast28Days,
    List<McpNutritionWeek> Weeks
);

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
