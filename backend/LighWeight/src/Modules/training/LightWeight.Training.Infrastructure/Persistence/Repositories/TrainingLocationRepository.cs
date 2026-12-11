using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Training.Infrastructure.Persistence.Repositories;

public class TrainingLocationRepository : ITrainingLocationRepository
{
    private readonly TrainingDbContext _dbContext;

    public TrainingLocationRepository(TrainingDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(TrainingLocation location, CancellationToken cancellationToken)
    {
        await _dbContext.TrainingLocations.AddAsync(location, cancellationToken);
    }

    public async Task<TrainingLocation?> GetByIdAsync(Guid locationId)
    {
        return await _dbContext.TrainingLocations
            .SingleOrDefaultAsync(l => l.Id == locationId);
    }

    public async Task<List<TrainingLocation>> GetByUserIdAsync(Guid userId)
    {
        return await _dbContext.TrainingLocations
            .Where(l => l.UserId == userId)
            .OrderBy(l => l.Name)
            .ToListAsync();
    }

    public async Task<bool> ExistsActiveByNameAsync(Guid userId, string name, Guid? excludeLocationId = null)
    {
        string normalized = name.Trim().ToLowerInvariant();
        return await _dbContext.TrainingLocations
            .AnyAsync(l => l.UserId == userId
                && l.Name.ToLower() == normalized
                && (excludeLocationId == null || l.Id != excludeLocationId));
    }

    public async Task<List<TrainingLocation>> GetByIdsIncludingDeletedAsync(IReadOnlyCollection<Guid> locationIds)
    {
        if (locationIds.Count == 0) return new();
        List<Guid> ids = locationIds.Distinct().ToList();
        return await _dbContext.TrainingLocations
            .IgnoreQueryFilters()
            .AsNoTracking()
            .Where(l => ids.Contains(l.Id))
            .ToListAsync();
    }
}
