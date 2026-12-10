using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetPhotoVault;

public sealed record GetPhotoVaultQuery(Guid UserId) : IQuery<PhotoVaultResponse?>;

public sealed record PhotoVaultResponse(
    byte[] Salt,
    int Iterations,
    byte[] WrappedKey,
    DateTime CreatedAt,
    DateTime UpdatedAt);
