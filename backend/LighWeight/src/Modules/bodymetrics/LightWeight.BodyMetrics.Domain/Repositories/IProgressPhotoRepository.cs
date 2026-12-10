using LightWeight.BodyMetrics.Domain.Aggregates;

namespace LightWeight.BodyMetrics.Domain.Repositories;

public interface IProgressPhotoRepository
{
    Task AddAsync(ProgressPhoto photo, CancellationToken cancellationToken = default);
    Task<ProgressPhoto?> GetByIdAsync(Guid photoId, CancellationToken cancellationToken = default);
    Task<int> CountOfUserAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>All progress photo metadata of a user, ordered from most recent. Used for vault reset and the comparator date index</summary>
    Task<List<ProgressPhoto>> GetAllOfUserAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Returns every photo belonging to a page of distinct UTC calendar dates (check-ins), from newest to oldest,
    /// together with the total number of distinct dates for the user so check-ins are never split across pages.
    /// </summary>
    Task<(List<ProgressPhoto> Photos, int TotalDates)> GetPageByDatesAsync(
        Guid userId,
        int skipDates,
        int takeDates,
        CancellationToken cancellationToken = default);
    /// <summary>Returns the subset of <paramref name="storageKeys"/> that still have a persisted photo row</summary>
    Task<HashSet<string>> GetExistingStorageKeysAsync(
        IReadOnlyCollection<string> storageKeys,
        CancellationToken cancellationToken = default);
    void Remove(ProgressPhoto photo);
    void RemoveRange(IEnumerable<ProgressPhoto> photos);
}
