using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using Microsoft.Extensions.Logging;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.DeleteProgressPhoto;

public sealed class DeleteProgressPhotoCommandHandler : ICommandHandler<DeleteProgressPhotoCommand>
{
    private readonly IProgressPhotoRepository _photos;
    private readonly IPhotoStorage _storage;
    private readonly IBodyMetricsUnitOfWork _uow;
    private readonly ILogger<DeleteProgressPhotoCommandHandler> _logger;

    public DeleteProgressPhotoCommandHandler(
        IProgressPhotoRepository photos,
        IPhotoStorage storage,
        IBodyMetricsUnitOfWork uow,
        ILogger<DeleteProgressPhotoCommandHandler> logger)
    {
        _photos = photos;
        _storage = storage;
        _uow = uow;
        _logger = logger;
    }

    public async Task HandleAsync(DeleteProgressPhotoCommand command, CancellationToken ct = default)
    {
        ProgressPhoto photo = await _photos.GetByIdAsync(command.PhotoId, ct)
            ?? throw new PhotoNotFoundApplicationException();

        if (photo.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        string storageKey = photo.StorageKey;

        // Order without outbox (delete): remove DB row first, then delete files from disk.
        // If file removal fails, the DB never references missing files and an orphan sweep can clean it up.
        _photos.Remove(photo);
        await _uow.SaveChangesAsync(ct);

        try
        {
            await _storage.DeleteAsync(storageKey, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Photo row {PhotoId} deleted, but removing files for {StorageKey} failed", command.PhotoId, storageKey);
        }
    }
}
