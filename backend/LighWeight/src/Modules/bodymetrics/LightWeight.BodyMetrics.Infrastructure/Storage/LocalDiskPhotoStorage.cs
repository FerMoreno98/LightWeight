using LightWeight.BodyMetrics.Application.Storage;

namespace LightWeight.BodyMetrics.Infrastructure.Storage;

/// <summary>
/// Persists client-side encrypted progress photo blobs on the local filesystem using atomic temp-file writes
/// and strict canonical path validation to prevent path traversal.
/// Layout: {RootPath}/{userId}/{photoId}.thumb and {RootPath}/{userId}/{photoId}.view
/// </summary>
public sealed class LocalDiskPhotoStorage : IPhotoStorage
{
    private static readonly StringComparison PathComparison = OperatingSystem.IsWindows()
        ? StringComparison.OrdinalIgnoreCase
        : StringComparison.Ordinal;

    private readonly string _rootPath;
    private readonly string _rootPathWithSeparator;

    public LocalDiskPhotoStorage(PhotoStorageOptions options)
    {
        if (options is null || string.IsNullOrWhiteSpace(options.RootPath))
            throw new ArgumentException("PhotoStorage RootPath must be configured", nameof(options));

        _rootPath = Path.GetFullPath(options.RootPath);
        _rootPathWithSeparator = _rootPath.EndsWith(Path.DirectorySeparatorChar)
            ? _rootPath
            : _rootPath + Path.DirectorySeparatorChar;
    }

    public async Task SaveAsync(string storageKey, Stream thumb, Stream view, CancellationToken cancellationToken = default)
    {
        string thumbPath = ResolveVariantPath(storageKey, PhotoFileVariant.Thumb);
        string viewPath = ResolveVariantPath(storageKey, PhotoFileVariant.View);

        string? directory = Path.GetDirectoryName(thumbPath);
        if (!string.IsNullOrEmpty(directory))
            Directory.CreateDirectory(directory);

        await WriteAtomicallyAsync(thumbPath, thumb, cancellationToken);
        try
        {
            await WriteAtomicallyAsync(viewPath, view, cancellationToken);
        }
        catch
        {
            // Avoid leaving a half-saved pair if writing the view blob fails
            DeleteFileIfExists(thumbPath);
            throw;
        }
    }

    public Task<Stream?> OpenReadAsync(string storageKey, PhotoFileVariant variant, CancellationToken cancellationToken = default)
    {
        string path = ResolveVariantPath(storageKey, variant);
        if (!File.Exists(path))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            bufferSize: 64 * 1024,
            options: FileOptions.Asynchronous | FileOptions.SequentialScan);

        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        DeleteFileIfExists(ResolveVariantPath(storageKey, PhotoFileVariant.Thumb));
        DeleteFileIfExists(ResolveVariantPath(storageKey, PhotoFileVariant.View));
        return Task.CompletedTask;
    }

    public Task DeleteAllOfUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            return Task.CompletedTask;

        string userDirectory = ResolveSafePath(userId.ToString("D"));
        if (Directory.Exists(userDirectory))
            Directory.Delete(userDirectory, recursive: true);

        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<string>> ListOlderThanAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_rootPath))
            return Task.FromResult<IReadOnlyList<string>>([]);

        List<string> result = [];

        foreach (string userDir in Directory.EnumerateDirectories(_rootPath))
        {
            cancellationToken.ThrowIfCancellationRequested();

            string dirName = Path.GetFileName(userDir);
            if (!Guid.TryParseExact(dirName, "D", out Guid userId))
                continue;

            Dictionary<string, DateTime> newestWriteByKey = new(StringComparer.Ordinal);

            try
            {
                foreach (string filePath in Directory.EnumerateFiles(userDir))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    if (!TryParsePhotoFileName(Path.GetFileName(filePath), out Guid photoId))
                        continue;

                    FileInfo info = new(filePath);
                    if (!info.Exists)
                        continue;

                    string storageKey = $"{userId:D}/{photoId:D}";
                    DateTime lastWriteUtc = info.LastWriteTimeUtc;

                    if (!newestWriteByKey.TryGetValue(storageKey, out DateTime currentNewest) || lastWriteUtc > currentNewest)
                        newestWriteByKey[storageKey] = lastWriteUtc;
                }
            }
            catch (DirectoryNotFoundException)
            {
                // User directory was removed concurrently (e.g. vault reset)
                continue;
            }

            foreach ((string storageKey, DateTime newestWriteUtc) in newestWriteByKey)
            {
                if (newestWriteUtc <= cutoffUtc)
                    result.Add(storageKey);
            }
        }

        return Task.FromResult<IReadOnlyList<string>>(result);
    }

    public Task<int> PurgeStaleTempFilesAsync(DateTime cutoffUtc, CancellationToken cancellationToken = default)
    {
        if (!Directory.Exists(_rootPath))
            return Task.FromResult(0);

        int deleted = 0;

        foreach (string userDir in Directory.EnumerateDirectories(_rootPath))
        {
            cancellationToken.ThrowIfCancellationRequested();

            string dirName = Path.GetFileName(userDir);
            if (!Guid.TryParseExact(dirName, "D", out _))
                continue;

            try
            {
                foreach (string tmpPath in Directory.EnumerateFiles(userDir, "*.tmp"))
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    FileInfo info = new(tmpPath);
                    if (!info.Exists || info.LastWriteTimeUtc > cutoffUtc)
                        continue;

                    try
                    {
                        File.Delete(tmpPath);
                        deleted++;
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                        // File is locked or was already removed; next nightly pass will retry if needed
                    }
                }

                DirectoryInfo dirInfo = new(userDir);
                if (dirInfo.Exists
                    && dirInfo.LastWriteTimeUtc <= cutoffUtc
                    && !Directory.EnumerateFileSystemEntries(userDir).Any())
                {
                    try
                    {
                        // Non-recursive: fails harmlessly if a concurrent upload creates a file in between
                        Directory.Delete(userDir, recursive: false);
                    }
                    catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
                    {
                    }
                }
            }
            catch (DirectoryNotFoundException)
            {
            }
        }

        return Task.FromResult(deleted);
    }

    private static bool TryParsePhotoFileName(string fileName, out Guid photoId)
    {
        const string thumbExt = ".thumb";
        const string viewExt = ".view";

        ReadOnlySpan<char> stem;
        if (fileName.EndsWith(thumbExt, PathComparison))
            stem = fileName.AsSpan(0, fileName.Length - thumbExt.Length);
        else if (fileName.EndsWith(viewExt, PathComparison))
            stem = fileName.AsSpan(0, fileName.Length - viewExt.Length);
        else
        {
            photoId = Guid.Empty;
            return false;
        }

        return Guid.TryParseExact(stem, "D", out photoId);
    }

    private string ResolveVariantPath(string storageKey, PhotoFileVariant variant)
    {
        if (string.IsNullOrWhiteSpace(storageKey) || storageKey.Contains("..", StringComparison.Ordinal))
            throw new ArgumentException("Invalid storage key", nameof(storageKey));

        string extension = variant switch
        {
            PhotoFileVariant.Thumb => ".thumb",
            PhotoFileVariant.View => ".view",
            _ => throw new ArgumentOutOfRangeException(nameof(variant), variant, "Unknown photo variant")
        };

        // Normalize forward slash storage keys ({userId}/{photoId}) to the OS path separator
        string normalizedRelative = storageKey.Replace('/', Path.DirectorySeparatorChar) + extension;
        return ResolveSafePath(normalizedRelative);
    }

    private string ResolveSafePath(string relativePath)
    {
        if (Path.IsPathRooted(relativePath))
            throw new ArgumentException("Storage path cannot be rooted", nameof(relativePath));

        string fullPath = Path.GetFullPath(Path.Combine(_rootPath, relativePath));
        if (!fullPath.StartsWith(_rootPathWithSeparator, PathComparison))
            throw new ArgumentException("Resolved storage path escapes configured root directory", nameof(relativePath));

        return fullPath;
    }

    private static async Task WriteAtomicallyAsync(string targetPath, Stream content, CancellationToken cancellationToken)
    {
        string tempPath = $"{targetPath}.{Guid.NewGuid():N}.tmp";
        try
        {
            await using (var fileStream = new FileStream(
                tempPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                bufferSize: 64 * 1024,
                options: FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                await content.CopyToAsync(fileStream, cancellationToken);
                await fileStream.FlushAsync(cancellationToken);
            }

            File.Move(tempPath, targetPath, overwrite: true);
        }
        catch
        {
            DeleteFileIfExists(tempPath);
            throw;
        }
    }

    private static void DeleteFileIfExists(string path)
    {
        if (File.Exists(path))
            File.Delete(path);
    }
}
