using LightWeight.Neat.Domain.Aggregates;

namespace LightWeight.Neat.Domain.Repositories;

/// <summary>Only the active (non-deleted) templates</summary>
public interface IActivityTemplateRepository
{
    Task AddAsync(ActivityTemplate template, CancellationToken cancellationToken);
    Task<ActivityTemplate?> GetByIdAsync(Guid templateId, CancellationToken cancellationToken);
    /// <summary>Every template of the user, ordered by name</summary>
    Task<List<ActivityTemplate>> GetOfAUserAsync(Guid userId, CancellationToken cancellationToken);
    /// <summary>Whether the user already has a template with that name (case-insensitive)</summary>
    Task<bool> ExistsActiveByNameAsync(Guid userId, string name, Guid? excludeTemplateId, CancellationToken cancellationToken);
}
