using LightWeight.Neat.Domain.Exceptions;

namespace LightWeight.Neat.Domain.Aggregates;

/// <summary>Limits shared by the templates and the logs. The kcal are approximate: they only stop typing mistakes</summary>
public static class ActivityLimits
{
    public const int MaxCaloriesPerTime = 5000;
    public const int MaxMinutesPerTime = 1440;
    /// <summary>Times of one activity in a day</summary>
    public const int MaxTimes = 100;

    internal static void EnsureCalories(int caloriesPerTime)
    {
        if (caloriesPerTime is < 1 or > MaxCaloriesPerTime)
            throw new InvalidActivityCaloriesDomainException();
    }

    internal static void EnsureMinutes(int? minutesPerTime)
    {
        if (minutesPerTime is < 1 or > MaxMinutesPerTime)
            throw new InvalidActivityMinutesDomainException();
    }

    internal static void EnsureTimes(int times)
    {
        if (times is < 1 or > MaxTimes)
            throw new InvalidActivityTimesDomainException();
    }
}
