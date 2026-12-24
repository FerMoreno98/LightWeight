using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Neat.Infrastructure.Persistence.Repositories;

public class ActivityLogRepository : IActivityLogRepository
{
    private readonly NeatDbContext _dbContext;

    public ActivityLogRepository(NeatDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(ActivityLog log, CancellationToken cancellationToken)
    {
        await _dbContext.ActivityLogs.AddAsync(log, cancellationToken);
    }

    public async Task<ActivityLog?> GetByIdAsync(Guid activityLogId, CancellationToken cancellationToken)
    {
        return await _dbContext.ActivityLogs.SingleOrDefaultAsync(l => l.Id == activityLogId, cancellationToken);
    }

    public async Task<ActivityLog?> GetOfATemplateAsync(Guid templateId, DateOnly date, CancellationToken cancellationToken)
    {
        return await _dbContext.ActivityLogs
            .SingleOrDefaultAsync(l => l.TemplateId == templateId && l.Date == date, cancellationToken);
    }

    public async Task<List<ActivityLog>> GetOfADayAsync(Guid userId, DateOnly date, CancellationToken cancellationToken)
    {
        return await _dbContext.ActivityLogs
            .AsNoTracking()
            .Where(l => l.UserId == userId && l.Date == date)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ActivityLog>> GetLatestOfAUserAsync(Guid userId, int count, CancellationToken cancellationToken)
    {
        return await _dbContext.ActivityLogs
            .AsNoTracking()
            .Where(l => l.UserId == userId)
            .OrderByDescending(l => l.Date)
            .ThenBy(l => l.Name)
            .ThenByDescending(l => l.Id)
            .Take(count)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<ActivityLog>> GetAllOfAUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        return await _dbContext.ActivityLogs
            .AsNoTracking()
            .Where(l => l.UserId == userId)
            .OrderBy(l => l.Date)
            .ToListAsync(cancellationToken);
    }

    public void Remove(ActivityLog log)
    {
        _dbContext.ActivityLogs.Remove(log);
    }
}
