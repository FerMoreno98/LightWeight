using LightWeight.BodyMetrics.Domain.Aggregates;
using LightWeight.BodyMetrics.Infrastructure.AI;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.BodyMetrics.Infrastructure.Persistence;

public class BodyMetricsDbContext(DbContextOptions<BodyMetricsDbContext> options) : DbContext(options)
{
    public DbSet<WeightMeasurement> WeightMeasurements => Set<WeightMeasurement>();
    public DbSet<Perimeters> Perimeters => Set<Perimeters>();
    public DbSet<SkinFolds> SkinFolds => Set<SkinFolds>();
    public DbSet<BodyFatMeasurement> BodyFatMeasurements => Set<BodyFatMeasurement>();
    public DbSet<BodyFatEstimationUsageEntity> BodyFatEstimationUsages => Set<BodyFatEstimationUsageEntity>();
    public DbSet<PhotoVault> PhotoVaults => Set<PhotoVault>();
    public DbSet<ProgressPhoto> ProgressPhotos => Set<ProgressPhoto>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("bodymetrics");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(BodyMetricsDbContext).Assembly);
    }
}
