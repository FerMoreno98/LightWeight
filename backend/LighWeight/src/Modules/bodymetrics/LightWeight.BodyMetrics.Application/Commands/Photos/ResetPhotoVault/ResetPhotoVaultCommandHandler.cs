using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Application.Storage;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using Microsoft.Extensions.Logging;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.ResetPhotoVault;

/// <summary>
/// Destructively resets a user's photo vault when they forget their photo password:
/// removes every progress photo and the vault itself from the database, then deletes the user's files on disk.
/// </summary>
public sealed class ResetPhotoVaultCommandHandler : ICommandHandler<ResetPhotoVaultCommand>
{
    private readonly IPhotoVaultRepository _vaults;
    private readonly IProgressPhotoRepository _photos;
    private readonly IPhotoStorage _storage;
    private readonly IBodyMetricsUnitOfWork _uow;
    private readonly ILogger<ResetPhotoVaultCommandHandler> _logger;

    public ResetPhotoVaultCommandHandler(
        IPhotoVaultRepository vaults,
        IProgressPhotoRepository photos,
        IPhotoStorage storage,
        IBodyMetricsUnitOfWork uow,
        ILogger<ResetPhotoVaultCommandHandler> logger)
    {
        _vaults = vaults;
        _photos = photos;
        _storage = storage;
        _uow = uow;
        _logger = logger;
    }

    public async Task HandleAsync(ResetPhotoVaultCommand command, CancellationToken ct = default)
    {
        PhotoVault vault = await _vaults.GetByUserIdAsync(command.UserId, ct)
            ?? throw new PhotoVaultNotFoundApplicationException();

        List<ProgressPhoto> userPhotos = await _photos.GetAllOfUserAsync(command.UserId, ct);

        // Order without outbox: delete DB records in a single transaction first, then purge disk directory.
        if (userPhotos.Count > 0)
            _photos.RemoveRange(userPhotos);

        _vaults.Remove(vault);
        await _uow.SaveChangesAsync(ct);

        try
        {
            await _storage.DeleteAllOfUserAsync(command.UserId, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Photo vault reset committed for user {UserId}, but disk cleanup failed", command.UserId);
        }
    }
}
