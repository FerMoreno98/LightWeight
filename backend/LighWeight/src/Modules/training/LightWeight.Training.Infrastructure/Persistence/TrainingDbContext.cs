namespace LightWeight.Training.Infrastructure.Persistence;

using LightWeight.Training.Application.Projections.UserNames;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using Microsoft.EntityFrameworkCore;





public class TrainingDbContext(DbContextOptions<TrainingDbContext> options) : DbContext(options)
{
    public DbSet<Macrocycle> Macrocycles => Set<Macrocycle>();
    public DbSet<Mesocycle> Mesocycles => Set<Mesocycle>();
    public DbSet<Microcycle> Microcycles => Set<Microcycle>();
    public DbSet<Program> Programs => Set<Program>();
    public DbSet<Exercise> Exercises => Set<Exercise>();
    public DbSet<TrainingLocation> TrainingLocations => Set<TrainingLocation>();
    public DbSet<TrainingSession> TrainingSessions => Set<TrainingSession>();
    public DbSet<UserNameProjection> UserNames => Set<UserNameProjection>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("training");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(TrainingDbContext).Assembly);
    }
}