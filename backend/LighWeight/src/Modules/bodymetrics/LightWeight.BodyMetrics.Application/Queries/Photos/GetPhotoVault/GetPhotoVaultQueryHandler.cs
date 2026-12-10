using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using LightWeight.shared.Mediator;

namespace LightWeight.BodyMetrics.Application.Queries.Photos.GetPhotoVault;

public sealed class GetPhotoVaultQueryHandler : IQueryHandler<GetPhotoVaultQuery, PhotoVaultResponse?>
{
    private readonly IPhotoVaultRepository _vaults;

    public GetPhotoVaultQueryHandler(IPhotoVaultRepository vaults)
    {
        _vaults = vaults;
    }

    public async Task<PhotoVaultResponse?> HandleAsync(GetPhotoVaultQuery query, CancellationToken ct = default)
    {
        if (query.UserId == Guid.Empty)
            return null;

        PhotoVault? vault = await _vaults.GetByUserIdAsync(query.UserId, ct);
        if (vault is null)
            return null;

        return new PhotoVaultResponse(
            vault.Salt,
            vault.Iterations,
            vault.WrappedKey,
            vault.CreatedAt,
            vault.UpdatedAt);
    }
}
