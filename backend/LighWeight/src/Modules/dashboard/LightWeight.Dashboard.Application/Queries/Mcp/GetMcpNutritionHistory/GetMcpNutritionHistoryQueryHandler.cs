using LightWeight.Dashboard.Application.Calculations;
using LightWeight.Dashboard.Application.Calculations.Neat;
using LightWeight.Dashboard.Application.Calculations.Nutrition;
using LightWeight.Dashboard.Application.Projections.BodyMetrics;
using LightWeight.Dashboard.Application.Projections.Neat;
using LightWeight.Dashboard.Application.Projections.Nutrition;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Dashboard.Application.Queries.Mcp.GetMcpNutritionHistory;

public sealed class GetMcpNutritionHistoryQueryHandler : IQueryHandler<GetMcpNutritionHistoryQuery, McpNutritionHistoryResponse>
{
    public const int MinWeeks = 1;
    public const int MaxWeeks = 52;

    private readonly INutritionProjectionStore _nutrition;
    private readonly IBodyMetricsProjectionStore _bodyMetrics;
    private readonly IActivityProjectionStore _activity;
    private readonly IClock _clock;

    public GetMcpNutritionHistoryQueryHandler
    (
        INutritionProjectionStore nutrition,
        IBodyMetricsProjectionStore bodyMetrics,
        IActivityProjectionStore activity,
        IClock clock
    )
    {
        _nutrition = nutrition;
        _bodyMetrics = bodyMetrics;
        _activity = activity;
        _clock = clock;
    }

    public async Task<McpNutritionHistoryResponse> HandleAsync(GetMcpNutritionHistoryQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        int weeks = Math.Clamp(query.Weeks, MinWeeks, MaxWeeks);
        DateOnly today = UserCalendar.Today(_clock.UtcNow);
        DateOnly cutoffWeekStart = NutritionCalculations.WeekStartOf(today.AddDays(-(weeks - 1) * 7));

        List<NutritionDayProjection> days = await _nutrition.GetDaysAsync(query.UserId, ct);
        List<WeightProjection> weights = await _bodyMetrics.GetWeightsAsync(query.UserId, ct);
        List<WeeklyAverage> weeklyWeights = WeeklyAverages.Calculate(weights.Select(w => (w.MeasuredAt, w.Weight)));
        Dictionary<DateOnly, decimal> weightByWeek = weeklyWeights
            .ToDictionary(w => DateOnly.FromDateTime(w.WeekStart), w => w.Average);

        List<McpNutritionWeek> nutritionWeeks = NutritionCalculations.Weeks(days, weeklyWeights)
            .Where(w => w.WeekStart >= cutoffWeekStart)
            .Select(w => new McpNutritionWeek
            (
                w.WeekStart,
                w.Calories,
                w.DaysLogged,
                w.ProteinPerKg,
                weightByWeek.TryGetValue(w.WeekStart, out decimal kg) ? kg : null
            ))
            .ToList();

        List<McpActivityWeek> activityWeeks = ActivityCalculations.Weeks(await _activity.GetOfAUserAsync(query.UserId, ct))
            .Where(w => w.WeekStart >= cutoffWeekStart)
            .Select(w => new McpActivityWeek(w.WeekStart, w.Calories, w.Times, w.ActiveDays))
            .ToList();

        return new McpNutritionHistoryResponse
        (
            weeks,
            NutritionCalculations.AverageCalories(days),
            NutritionCalculations.RecentCalories(days, today),
            nutritionWeeks,
            activityWeeks
        );
    }
}
