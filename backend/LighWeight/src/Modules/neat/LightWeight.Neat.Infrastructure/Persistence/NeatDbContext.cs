using LightWeight.Neat.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;

namespace LightWeight.Neat.Infrastructure.Persistence;

public class NeatDbContext(DbContextOptions<NeatDbContext> options) : DbContext(options)
{
    public DbSet<ActivityTemplate> ActivityTemplates => Set<ActivityTemplate>();
    public DbSet<ActivityLog> ActivityLogs => Set<ActivityLog>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasDefaultSchema("neat");
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(NeatDbContext).Assembly);
    }
}
