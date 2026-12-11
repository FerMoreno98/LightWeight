using LightWeight.Training.Domain.Aggregates;

namespace LightWeight.Training.Domain.Repositories;

public interface ITrainingLocationRepository
{
    Task AddAsync(TrainingLocation location, CancellationToken cancellationToken);
    /// <summary>Returns the active (non-deleted) location, or null</summary>
    Task<TrainingLocation?> GetByIdAsync(Guid locationId);
    /// <summary>All active locations of the user, ordered by name</summary>
    Task<List<TrainingLocation>> GetByUserIdAsync(Guid userId);
    /// <summary>Checks whether the user already has an active location with the same name (case-insensitive)</summary>
    Task<bool> ExistsActiveByNameAsync(Guid userId, string name, Guid? excludeLocationId = null);
    /// <summary>Loads locations by id including soft deleted ones, for resolving names in history and events</summary>
    Task<List<TrainingLocation>> GetByIdsIncludingDeletedAsync(IReadOnlyCollection<Guid> locationIds);
}
