using LightWeight.BodyMetrics.Application.Exceptions;
using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.BodyMetrics.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.CreatePhotoVault;

public sealed class CreatePhotoVaultCommandHandler : ICommandHandler<CreatePhotoVaultCommand, Guid>
{
    private readonly IPhotoVaultRepository _vaults;
    private readonly IBodyMetricsUnitOfWork _uow;
    private readonly IClock _clock;

    public CreatePhotoVaultCommandHandler(IPhotoVaultRepository vaults, IBodyMetricsUnitOfWork uow, IClock clock)
    {
        _vaults = vaults;
        _uow = uow;
        _clock = clock;
    }

    public async Task<Guid> HandleAsync(CreatePhotoVaultCommand command, CancellationToken ct = default)
    {
        if (await _vaults.ExistsForUserAsync(command.UserId, ct))
            throw new PhotoVaultAlreadyExistsApplicationException();

        PhotoVault vault = PhotoVault.Create(
            command.UserId,
            command.Salt,
            command.Iterations,
            command.WrappedKey,
            _clock.UtcNow);

        await _vaults.AddAsync(vault, ct);
        await _uow.SaveChangesAsync(ct);
        return vault.Id;
    }
}
