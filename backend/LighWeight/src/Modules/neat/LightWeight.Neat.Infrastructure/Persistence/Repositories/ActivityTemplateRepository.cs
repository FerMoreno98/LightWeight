using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Neat.Infrastructure.Persistence.Repositories;

// The deleted templates are left out by the query filter of the configuration
public class ActivityTemplateRepository : IActivityTemplateRepository
{
    private readonly NeatDbContext _dbContext;

    public ActivityTemplateRepository(NeatDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ActivityTemplate template, CancellationToken cancellationToken)
    {
        await _dbContext.ActivityTemplates.AddAsync(template, cancellationToken);
    }

    public async Task<ActivityTemplate?> GetByIdAsync(Guid templateId, CancellationToken cancellationToken)
    {
        return await _dbContext.ActivityTemplates.SingleOrDefaultAsync(t => t.Id == templateId, cancellationToken);
    }

    public async Task<List<ActivityTemplate>> GetOfAUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _dbContext.ActivityTemplates
            .AsNoTracking()
            .Where(t => t.UserId == userId)
            .OrderBy(t => t.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<bool> ExistsActiveByNameAsync(Guid userId, string name, Guid? excludeTemplateId, CancellationToken cancellationToken)
    {
        string normalized = name.Trim().ToLowerInvariant();
        return await _dbContext.ActivityTemplates
            .AnyAsync(t => t.UserId == userId
                && t.Name.ToLower() == normalized
                && (excludeTemplateId == null || t.Id != excludeTemplateId), cancellationToken);
    }
}
