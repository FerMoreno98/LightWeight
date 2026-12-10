using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.ChangePhotoVaultPassword;

public sealed record ChangePhotoVaultPasswordCommand(
    Guid UserId,
    byte[] Salt,
    int Iterations,
    byte[] WrappedKey) : ICommand;
