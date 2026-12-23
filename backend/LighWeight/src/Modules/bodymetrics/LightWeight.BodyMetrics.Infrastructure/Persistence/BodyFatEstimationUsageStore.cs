using LightWeight.BodyMetrics.Application.AI;
using LightWeight.BodyMetrics.Infrastructure.AI;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.BodyMetrics.Infrastructure.Persistence;

public sealed class BodyFatEstimationUsageStore : IBodyFatEstimationUsageStore
{
    private readonly BodyMetricsDbContext _dbContext;

    public BodyFatEstimationUsageStore(BodyMetricsDbContext dbContext)
        => _dbContext = dbContext;

    public Task<int> CountUserConsumedSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default)
        => _dbContext.BodyFatEstimationUsages.AsNoTracking()
            .CountAsync(u => u.UserId == userId && u.RequestedAtUtc >= sinceUtc && u.Succeeded && u.Estimable, ct);

    public Task<int> CountGlobalConsumedSinceAsync(DateTime sinceUtc, CancellationToken ct = default)
        => _dbContext.BodyFatEstimationUsages.AsNoTracking()
            .CountAsync(u => u.RequestedAtUtc >= sinceUtc && u.Succeeded, ct);

    public Task<int> CountUserAttemptsSinceAsync(Guid userId, DateTime sinceUtc, CancellationToken ct = default)
        => _dbContext.BodyFatEstimationUsages.AsNoTracking()
            .CountAsync(u => u.UserId == userId && u.RequestedAtUtc >= sinceUtc, ct);

    public async Task RecordAttemptAsync(BodyFatEstimationUsageRecord record, CancellationToken ct = default)
    {
        _dbContext.BodyFatEstimationUsages.Add(new BodyFatEstimationUsageEntity
        {
            Id = record.Id,
            UserId = record.UserId,
            RequestedAtUtc = record.RequestedAtUtc,
            Model = record.Model,
            Succeeded = record.Succeeded,
            Estimable = record.Estimable,
            InputTokens = record.InputTokens,
            OutputTokens = record.OutputTokens
        });
        await _dbContext.SaveChangesAsync(ct);
    }
}
