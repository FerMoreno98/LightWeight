using LightWeight.BodyMetrics.Domain.Aggregates;

namespace LightWeight.BodyMetrics.Domain.Repositories;

public interface IBodyFatMeasurementRepository
{
    Task AddAsync(BodyFatMeasurement measurement, CancellationToken cancellationToken);
    Task<BodyFatMeasurement?> GetByIdAsync(Guid measurementId);
    /// <summary>The latest body fat measurements of a user, from the most recent</summary>
    Task<List<BodyFatMeasurement>> GetLatestOfAUserAsync(Guid userId, int count);
    /// <summary>Every body fat measurement of a user. Only to publish them again when the dashboard rebuilds its projections</summary>
    Task<List<BodyFatMeasurement>> GetAllOfAUserAsync(Guid userId);
    /// <summary>Deletes the measurement when saving. Call <see cref="BodyFatMeasurement.Delete"/> first so the event is raised</summary>
    void Remove(BodyFatMeasurement measurement);
}
