using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Application.Utils;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;
using Microsoft.Extensions.Logging;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.UploadProgressPhoto;

public sealed class UploadProgressPhotoCommandHandler : ICommandHandler<UploadProgressPhotoCommand, Guid>
{
    private readonly IPhotoVaultRepository _vaults;
    private readonly IProgressPhotoRepository _photos;
    private readonly IPhotoStorage _storage;
    private readonly IBodyMetricsUnitOfWork _uow;
    private readonly IClock _clock;
    private readonly ILogger<UploadProgressPhotoCommandHandler> _logger;

    public UploadProgressPhotoCommandHandler(
        IPhotoVaultRepository vaults,
        IProgressPhotoRepository photos,
        IPhotoStorage storage,
        IBodyMetricsUnitOfWork uow,
        IClock clock,
        ILogger<UploadProgressPhotoCommandHandler> logger)
    {
        _vaults = vaults;
        _photos = photos;
        _storage = storage;
        _uow = uow;
        _clock = clock;
        _logger = logger;
    }

    public async Task<Guid> HandleAsync(UploadProgressPhotoCommand command, CancellationToken ct = default)
    {
        // A user must have an active photo vault before uploading encrypted photos
        if (!await _vaults.ExistsForUserAsync(command.UserId, ct))
            throw new PhotoVaultNotFoundApplicationException();

        int currentCount = await _photos.CountOfUserAsync(command.UserId, ct);
        if (currentCount >= ProgressPhoto.MaxPhotosPerUser)
            throw new PhotoQuotaExceededApplicationException();

        // Validate domain invariants (date, pose, sizes) before touching disk
        ProgressPhoto photo = ProgressPhoto.Create(
            command.UserId,
            UtcDate.Normalize(command.TakenAt),
            command.Pose,
            command.ThumbSize,
            command.ViewSize,
            _clock.UtcNow);

        // Order without outbox (upload): write encrypted files first, persist DB row second.
        // If DB persistence fails, compensate by deleting the written files so no orphan stays on disk.
        await _storage.SaveAsync(photo.StorageKey, command.Thumb, command.View, ct);

        try
        {
            await _photos.AddAsync(photo, ct);
            await _uow.SaveChangesAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Database save failed after writing photo files {StorageKey}; compensating by deleting files", photo.StorageKey);
            try
            {
                await _storage.DeleteAsync(photo.StorageKey, CancellationToken.None);
            }
            catch (Exception cleanupEx)
            {
                _logger.LogError(cleanupEx, "Compensation failed: orphan photo files may remain for {StorageKey}", photo.StorageKey);
            }
            throw;
        }

        return photo.Id;
    }
}
