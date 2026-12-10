using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.CreatePhotoVault;

public sealed record CreatePhotoVaultCommand(
    Guid UserId,
    byte[] Salt,
    int Iterations,
    byte[] WrappedKey) : ICommand<Guid>;
