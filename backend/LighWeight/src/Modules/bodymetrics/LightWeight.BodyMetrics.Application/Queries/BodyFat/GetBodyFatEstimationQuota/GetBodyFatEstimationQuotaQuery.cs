using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatEstimationQuota;

public sealed record GetBodyFatEstimationQuotaQuery(Guid UserId) : IQuery<BodyFatEstimationQuotaResponse>;

public sealed record BodyFatEstimationQuotaResponse(
    bool IsEnabled,
    int MonthlyLimit,
    int UsedThisMonth,
    int RemainingThisMonth,
    bool GlobalQuotaAvailable,
    DateTime ResetsAtUtc);
