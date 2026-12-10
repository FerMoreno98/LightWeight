using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.ResetPhotoVault;

public sealed record ResetPhotoVaultCommand(Guid UserId) : ICommand;
