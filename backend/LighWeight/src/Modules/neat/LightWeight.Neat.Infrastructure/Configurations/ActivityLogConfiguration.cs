using LightWeight.Neat.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.Neat.Infrastructure.Configurations;

public class ActivityLogConfiguration : IEntityTypeConfiguration<ActivityLog>
{
    public void Configure(EntityTypeBuilder<ActivityLog> builder)
    {
        builder.ToTable("neat_ActivityLogs");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(l => l.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(l => l.TemplateId).HasColumnName("TemplateId").IsRequired();
        builder.Property(l => l.Date).HasColumnName("Date").IsRequired();
        builder.Property(l => l.Name).HasColumnName("Name").HasMaxLength(100).IsRequired();
        builder.Property(l => l.Times).HasColumnName("Times").IsRequired();
        builder.Property(l => l.CaloriesPerTime).HasColumnName("CaloriesPerTime").IsRequired();
        builder.Property(l => l.MinutesPerTime).HasColumnName("MinutesPerTime");
        // One row per activity and day
        builder.HasIndex(l => new { l.TemplateId, l.Date }).IsUnique().HasDatabaseName("Ux_ActivityLogs_TemplateId_Date");
        builder.HasIndex(l => new { l.UserId, l.Date }).HasDatabaseName("Ix_ActivityLogs_UserId_Date");
        builder.Ignore(l => l.TotalCalories);
        builder.Ignore(l => l.DomainEvents);
    }
}
