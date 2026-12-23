namespace LightWeight.BodyMetrics.Application.AI;

/// <summary>Audit/quota record of one visual body fat estimation attempt (independent from saved measurements)</summary>
public sealed record BodyFatEstimationUsageRecord(
    Guid Id,
    Guid UserId,
    DateTime RequestedAtUtc,
    string Model,
    bool Succeeded,
    bool Estimable,
    int? InputTokens,
    int? OutputTokens);

/// <summary>Persisted monthly/hourly quota tracking for visual body fat estimations</summary>
public interface IBodyFatEstimationUsageStore
{
    /// <summary>Successful estimable calls by a user since <paramref name="sinceUtc"/> (counts toward user's monthly quota)</summary>
    Task<int> CountUserConsumedSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>All successful provider calls across all users since <paramref name="sinceUtc"/> (counts toward global monthly cap)</summary>
    Task<int> CountGlobalConsumedSinceAsync(DateTime sinceUtc, CancellationToken ct = default);

    /// <summary>All attempts by a user since <paramref name="sinceUtc"/> (anti-spam protection)</summary>
    Task<int> CountUserAttemptsSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default);

    Task RecordAttemptAsync(BodyFatEstimationUsageRecord record, CancellationToken ct = default);
}
