using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.BodyMetrics.Infrastructure.Persistence.Repositories;

public class PhotoVaultRepository : IPhotoVaultRepository
{
    private readonly BodyMetricsDbContext _dbContext;

    public PhotoVaultRepository(BodyMetricsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task<PhotoVault?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.PhotoVaults.SingleOrDefaultAsync(v => v.UserId == userId, cancellationToken);
    }

    public async Task<bool> ExistsForUserAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        return await _dbContext.PhotoVaults.AsNoTracking().AnyAsync(v => v.UserId == userId, cancellationToken);
    }

    public async Task AddAsync(PhotoVault vault, CancellationToken cancellationToken = default)
    {
        await _dbContext.PhotoVaults.AddAsync(vault, cancellationToken);
    }

    public void Remove(PhotoVault vault)
    {
        _dbContext.PhotoVaults.Remove(vault);
    }
}
