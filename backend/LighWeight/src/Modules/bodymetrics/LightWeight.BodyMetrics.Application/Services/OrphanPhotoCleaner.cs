using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Types;
using Microsoft.Extensions.Logging;

namespace LightWeight.BodyMetrics.Application.Services;

/// <summary>Summary of a single orphan photo cleanup pass</summary>
public sealed record OrphanPhotoCleanupResult(int DeletedPhotos, int PurgedTempFiles, int FailedDeletions);

/// <summary>
/// Reconciles stored encrypted photo blobs against persisted database rows without requiring an outbox table.
/// Only files older than <see cref="MinOrphanAge"/> are inspected so concurrent in-flight uploads are never touched.
/// </summary>
public sealed class OrphanPhotoCleaner
{
    /// <summary>Grace period before a blob without a DB row is considered an orphan</summary>
    public static readonly TimeSpan MinOrphanAge = TimeSpan.FromHours(1);

    /// <summary>Number of storage keys checked per database round-trip</summary>
    public const int LookupBatchSize = 500;

    private readonly IProgressPhotoRepository _photos;
    private readonly IPhotoStorage _storage;
    private readonly IClock _clock;
    private readonly ILogger<OrphanPhotoCleaner> _logger;

    public OrphanPhotoCleaner(
        IProgressPhotoRepository photos,
        IPhotoStorage storage,
        IClock clock,
        ILogger<OrphanPhotoCleaner> logger)
    {
        _photos = photos;
        _storage = storage;
        _clock = clock;
        _logger = logger;
    }

    public async Task<OrphanPhotoCleanupResult> CleanAsync(CancellationToken ct = default)
    {
        DateTime cutoffUtc = _clock.UtcNow - MinOrphanAge;
        int purgedTempFiles = await _storage.PurgeStaleTempFilesAsync(cutoffUtc, ct);

        IReadOnlyList<string> candidates = await _storage.ListOlderThanAsync(cutoffUtc, ct);
        if (candidates.Count == 0)
            return new OrphanPhotoCleanupResult(0, purgedTempFiles, 0);

        int deletedPhotos = 0;
        int failedDeletions = 0;

        foreach (string[] batch in candidates.Chunk(LookupBatchSize))
        {
            ct.ThrowIfCancellationRequested();

            HashSet<string> existingKeys = await _photos.GetExistingStorageKeysAsync(batch, ct);

            foreach (string storageKey in batch)
            {
                if (existingKeys.Contains(storageKey))
                    continue;

                try
                {
                    await _storage.DeleteAsync(storageKey, ct);
                    deletedPhotos++;
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    failedDeletions++;
                    _logger.LogWarning(ex, "Failed to delete orphan photo files for {StorageKey}", storageKey);
                }
            }
        }

        return new OrphanPhotoCleanupResult(deletedPhotos, purgedTempFiles, failedDeletions);
    }
}
