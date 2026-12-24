using LightWeight.Dashboard.Application.Projections.Neat;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.Dashboard.Infrastructure.Configurations;

// The key is the ActivityLogId of neat (never generated here)
public class ActivityProjectionConfiguration : IEntityTypeConfiguration<ActivityProjection>
{
    public void Configure(EntityTypeBuilder<ActivityProjection> builder)
    {
        builder.ToTable("dashboard_Activities");
        builder.HasKey(a => a.ActivityLogId);
        builder.Property(a => a.ActivityLogId).ValueGeneratedNever();
        builder.Property(a => a.Name).HasMaxLength(100);
        builder.HasIndex(a => new { a.UserId, a.Date }).HasDatabaseName("Ix_Activities_UserId_Date");
    }
}
