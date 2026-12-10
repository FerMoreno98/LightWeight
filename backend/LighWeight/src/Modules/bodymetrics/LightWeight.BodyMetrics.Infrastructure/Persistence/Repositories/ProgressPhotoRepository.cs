using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.BodyMetrics.Infrastructure.Persistence.Repositories;

public class ProgressPhotoRepository : IProgressPhotoRepository
{
    private readonly BodyMetricsDbContext _dbContext;

    public ProgressPhotoRepository(BodyMetricsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ProgressPhoto photo, CancellationToken cancellationToken = default)
    {
        await _dbContext.ProgressPhotos.AddAsync(photo, cancellationToken);
    }

    public async Task<ProgressPhoto?> GetByIdAsync(Guid photoId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ProgressPhotos.SingleOrDefaultAsync(p => p.Id == photoId, cancellationToken);
    }

    public async Task<int> CountOfUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ProgressPhotos.AsNoTracking().CountAsync(p => p.UserId == userId, cancellationToken);
    }

    public async Task<List<ProgressPhoto>> GetAllOfUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.ProgressPhotos
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.TakenAt)
            .ThenByDescending(p => p.Id)
            .ToListAsync(cancellationToken);
    }

    public async Task<(List<ProgressPhoto> Photos, int TotalDates)> GetPageByDatesAsync(
        Guid userId,
        int skipDates,
        int takeDates,
        CancellationToken cancellationToken = default)
    {
        // Index-only scan on (UserId, TakenAt) bounded by MaxPhotosPerUser (300) — keeps UTC calendar date
        // grouping deterministic without provider-specific timezone SQL functions.
        List<DateTime> timestamps = await _dbContext.ProgressPhotos
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .Select(p => p.TakenAt)
            .ToListAsync(cancellationToken);

        List<DateOnly> distinctDates = timestamps
            .Select(DateOnly.FromDateTime)
            .Distinct()
            .OrderByDescending(d => d)
            .ToList();

        int totalDates = distinctDates.Count;
        if (totalDates == 0)
            return ([], 0);

        HashSet<DateOnly> pageDates = distinctDates
            .Skip(skipDates)
            .Take(takeDates)
            .ToHashSet();

        if (pageDates.Count == 0)
            return ([], totalDates);

        DateTime minUtc = pageDates.Min().ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);
        DateTime maxExclusiveUtc = pageDates.Max().AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc);

        List<ProgressPhoto> candidates = await _dbContext.ProgressPhotos
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.TakenAt >= minUtc && p.TakenAt < maxExclusiveUtc)
            .OrderByDescending(p => p.TakenAt)
            .ThenByDescending(p => p.Id)
            .ToListAsync(cancellationToken);

        List<ProgressPhoto> pagePhotos = candidates
            .Where(p => pageDates.Contains(DateOnly.FromDateTime(p.TakenAt)))
            .ToList();

        return (pagePhotos, totalDates);
    }

    public async Task<HashSet<string>> GetExistingStorageKeysAsync(
        IReadOnlyCollection<string> storageKeys,
        CancellationToken cancellationToken = default)
    {
        if (storageKeys.Count == 0)
            return [];

        // Uses the unique index Ux_ProgressPhotos_StorageKey for an index-only lookup
        List<string> existing = await _dbContext.ProgressPhotos
            .AsNoTracking()
            .Where(p => storageKeys.Contains(p.StorageKey))
            .Select(p => p.StorageKey)
            .ToListAsync(cancellationToken);

        return existing.ToHashSet(StringComparer.Ordinal);
    }

    public void Remove(ProgressPhoto photo)
    {
        _dbContext.ProgressPhotos.Remove(photo);
    }

    public void RemoveRange(IEnumerable<ProgressPhoto> photos)
    {
        _dbContext.ProgressPhotos.RemoveRange(photos);
    }
}
