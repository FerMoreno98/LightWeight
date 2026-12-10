using LightWeight.BodyMetrics.Domain.Aggregates;

namespace LightWeight.BodyMetrics.Domain.Repositories;

public interface IPhotoVaultRepository
{
    Task<PhotoVault?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<bool> ExistsForUserAsync(Guid userId, CancellationToken cancellationToken = default);
    Task AddAsync(PhotoVault vault, CancellationToken cancellationToken = default);
    void Remove(PhotoVault vault);
}
