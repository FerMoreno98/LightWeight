namespace LightWeight.BodyMetrics.Application.Storage;

/// <summary>Encrypted file variant stored for each progress photo</summary>
public enum PhotoFileVariant
{
    Thumb = 0,
    View = 1
}

/// <summary>
/// Port for persisting and reading client-side encrypted progress photo blobs.
/// Implementations treat all streams as opaque ciphertext and never decode image contents.
/// </summary>
public interface IPhotoStorage
{
    /// <summary>Saves both encrypted variants (.thumb and .view) under the aggregate's deterministic storage key</summary>
    Task SaveAsync(string storageKey, Stream thumb, Stream view, CancellationToken cancellationToken = default);
    /// <summary>Opens a read-only stream for the requested variant, or null if the file does not exist</summary>
    Task<Stream?> OpenReadAsync(string storageKey, PhotoFileVariant variant, CancellationToken cancellationToken = default);
    /// <summary>Deletes both variants for a photo. Idempotent if files are already absent</summary>
    Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default);
    /// <summary>Deletes every stored photo file belonging to a user (used on vault reset). Idempotent</summary>
    Task DeleteAllOfUserAsync(Guid userId, CancellationToken cancellationToken = default);
    /// <summary>
    /// Lists storage keys whose stored files were all last modified at or before <paramref name="cutoffUtc"/>.
    /// Used by the nightly orphan sweep so in-flight uploads are never candidates.
    /// </summary>
    Task<IReadOnlyList<string>> ListOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);
    /// <summary>Deletes abandoned temporary write files (and empty stale user folders) older than <paramref name="cutoffUtc"/></summary>
    Task<int> PurgeStaleTempFilesAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default);
}
