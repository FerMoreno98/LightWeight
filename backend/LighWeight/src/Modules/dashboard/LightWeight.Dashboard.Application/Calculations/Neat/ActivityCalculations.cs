using LightWeight.Dashboard.Application.Calculations.Nutrition;
using LightWeight.Dashboard.Application.Projections.Neat;

namespace LightWeight.Dashboard.Application.Calculations.Neat;

/// <param name="WeekStart">Monday of the week (calendar day of the user)</param>
/// <param name="Calories">Approximate kcal of all the activities of the week: a total, not a daily average</param>
/// <param name="Times">Times the user did any activity</param>
/// <param name="ActiveDays">Days of the week with some activity (1-7)</param>
public sealed record ActivityWeek(DateOnly WeekStart, int Calories, int Times, int ActiveDays);

/// <summary>
/// Calculations over the logged activities, done when reading. Their kcal are approximate, so they are
/// never subtracted from the eaten ones
/// </summary>
public static class ActivityCalculations
{
    /// <summary>One entry per week with activity, from the oldest. A week without any is left out: it is "no data", not 0 kcal</summary>
    public static List<ActivityWeek> Weeks(IEnumerable<ActivityProjection> activities)
        => activities
            .GroupBy(a => NutritionCalculations.WeekStartOf(a.Date))
            .OrderBy(w => w.Key)
            .Select(w => new ActivityWeek(
                w.Key,
                w.Sum(a => a.Times * a.CaloriesPerTime),
                w.Sum(a => a.Times),
                w.Select(a => a.Date).Distinct().Count()))
            .ToList();
}
