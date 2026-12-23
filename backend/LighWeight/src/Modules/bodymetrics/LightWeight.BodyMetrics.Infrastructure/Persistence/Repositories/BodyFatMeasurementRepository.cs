using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Domain.Repositories;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.BodyMetrics.Infrastructure.Persistence.Repositories;

public class BodyFatMeasurementRepository : IBodyFatMeasurementRepository
{
    private readonly BodyMetricsDbContext _dbContext;

    public BodyFatMeasurementRepository(BodyMetricsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    public async Task AddAsync(BodyFatMeasurement measurement, CancellationToken cancellationToken)
    {
        await _dbContext.BodyFatMeasurements.AddAsync(measurement, cancellationToken);
    }

    public async Task<BodyFatMeasurement?> GetByIdAsync(Guid measurementId)
    {
        return await _dbContext.BodyFatMeasurements.SingleOrDefaultAsync(b => b.Id == measurementId);
    }

    public async Task<List<BodyFatMeasurement>> GetLatestOfAUserAsync(Guid userId, int count)
    {
        // The id breaks ties between measurements taken at the same moment, so the order is stable
        return await _dbContext.BodyFatMeasurements
            .Where(b => b.UserId == userId)
            .OrderByDescending(b => b.MeasuredAt)
            .ThenByDescending(b => b.Id)
            .Take(count)
            .ToListAsync();
    }

    public async Task<List<BodyFatMeasurement>> GetAllOfAUserAsync(Guid userId)
    {
        return await _dbContext.BodyFatMeasurements
            .Where(b => b.UserId == userId)
            .OrderBy(b => b.MeasuredAt)
            .ToListAsync();
    }

    public void Remove(BodyFatMeasurement measurement)
    {
        _dbContext.BodyFatMeasurements.Remove(measurement);
    }
}
