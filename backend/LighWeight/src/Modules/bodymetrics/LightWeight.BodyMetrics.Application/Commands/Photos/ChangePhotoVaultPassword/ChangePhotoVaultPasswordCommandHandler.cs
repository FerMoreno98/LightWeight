using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.ChangePhotoVaultPassword;

public sealed class ChangePhotoVaultPasswordCommandHandler : ICommandHandler<ChangePhotoVaultPasswordCommand>
{
    private readonly IPhotoVaultRepository _vaults;
    private readonly IBodyMetricsUnitOfWork _uow;
    private readonly IClock _clock;

    public ChangePhotoVaultPasswordCommandHandler(IPhotoVaultRepository vaults, IBodyMetricsUnitOfWork uow, IClock clock)
    {
        _vaults = vaults;
        _uow = uow;
        _clock = clock;
    }

    public async Task HandleAsync(ChangePhotoVaultPasswordCommand command, CancellationToken ct = default)
    {
        PhotoVault vault = await _vaults.GetByUserIdAsync(command.UserId, ct)
            ?? throw new PhotoVaultNotFoundApplicationException();

        vault.ChangePassword(command.Salt, command.Iterations, command.WrappedKey, _clock.UtcNow);
        await _uow.SaveChangesAsync(ct);
    }
}
