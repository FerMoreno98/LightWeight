using LightWeight.Neat.Domain.Aggregates;

namespace LightWeight.Neat.Domain.Repositories;

public interface IActivityLogRepository
{
    Task AddAsync(ActivityLog log, CancellationToken cancellationToken);
    Task<ActivityLog?> GetByIdAsync(Guid activityLogId, CancellationToken cancellationToken);
    /// <summary>The log of a template in a day: there is one at most</summary>
    Task<ActivityLog?> GetOfATemplateAsync(Guid templateId, DateOnly date, CancellationToken cancellationToken);
    Task<List<ActivityLog>> GetOfADayAsync(Guid userId, DateOnly date, CancellationToken cancellationToken);
    /// <summary>The latest logs of a user, from the most recent day</summary>
    Task<List<ActivityLog>> GetLatestOfAUserAsync(Guid userId, int count, CancellationToken cancellationToken);
    /// <summary>Every log of a user. Only to publish them again when the dashboard rebuilds its projections</summary>
    Task<List<ActivityLog>> GetAllOfAUserAsync(Guid userId, CancellationToken cancellationToken);
    /// <summary>Deletes the log when saving. Call <see cref="ActivityLog.Delete"/> first so the event is raised</summary>
    void Remove(ActivityLog log);
}
