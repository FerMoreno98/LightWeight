using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Utils;

/// <summary>When the nightly orphan photo sweep runs: every day at 04:00 in Europe/Madrid</summary>
public static class PhotoCleanupSchedule
{
    /// <summary>
    /// 04:00 always exists and is never repeated in Madrid (DST transitions happen at 02:00/03:00),
    /// and sits 30 minutes after the FatSecret nightly sync (03:30) so background jobs do not overlap.
    /// </summary>
    public static readonly TimeOnly RunAt = new(4, 0);

    /// <summary>The next scheduled run strictly after <paramref name="utcNow"/>, in UTC</summary>
    public static DateTime NextRunUtc(DateTime utcNow)
    {
        DateOnly today = UserCalendar.Today(utcNow);
        DateTime run = ToUtc(today);
        return run > utcNow ? run : ToUtc(today.AddDays(1));
    }

    private static DateTime ToUtc(DateOnly day)
        => TimeZoneInfo.ConvertTimeToUtc(day.ToDateTime(RunAt, DateTimeKind.Unspecified), UserCalendar.TimeZone);
}
