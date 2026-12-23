using LightWeight.BodyMetrics.Application.AI;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Queries.BodyFat.GetBodyFatEstimationQuota;

public sealed class GetBodyFatEstimationQuotaQueryHandler
    : IQueryHandler<GetBodyFatEstimationQuotaQuery, BodyFatEstimationQuotaResponse>
{
    private readonly IBodyFatVisionEstimator _estimator;
    private readonly IBodyFatEstimationUsageStore _usageStore;
    private readonly BodyFatAiOptions _options;
    private readonly IClock _clock;

    public GetBodyFatEstimationQuotaQueryHandler
    (
        IBodyFatVisionEstimator estimator,
        IBodyFatEstimationUsageStore usageStore,
        BodyFatAiOptions options,
        IClock clock
    )
    {
        _estimator = estimator;
        _usageStore = usageStore;
        _options = options;
        _clock = clock;
    }

    public async Task<BodyFatEstimationQuotaResponse> HandleAsync(GetBodyFatEstimationQuotaQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        DateTime now = _clock.UtcNow;
        DateTime monthStartUtc = new(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        DateTime resetsAtUtc = monthStartUtc.AddMonths(1);

        int monthlyLimit = Math.Max(0, _options.MonthlyUserQuota);
        if (!_estimator.IsConfigured)
        {
            return new BodyFatEstimationQuotaResponse(
                IsEnabled: false,
                MonthlyLimit: monthlyLimit,
                UsedThisMonth: 0,
                RemainingThisMonth: 0,
                GlobalQuotaAvailable: false,
                ResetsAtUtc: resetsAtUtc);
        }

        int usedThisMonth = await _usageStore.CountUserConsumedSinceAsync(query.UserId, monthStartUtc, ct);
        int globalUsed = await _usageStore.CountGlobalConsumedSinceAsync(monthStartUtc, ct);

        int remaining = Math.Max(0, monthlyLimit - usedThisMonth);
        bool globalAvailable = globalUsed < Math.Max(0, _options.MonthlyGlobalQuota);

        return new BodyFatEstimationQuotaResponse(
            IsEnabled: true,
            MonthlyLimit: monthlyLimit,
            UsedThisMonth: usedThisMonth,
            RemainingThisMonth: globalAvailable ? remaining : 0,
            GlobalQuotaAvailable: globalAvailable,
            ResetsAtUtc: resetsAtUtc);
    }
}
