using LightWeight.BodyMetrics.Infrastructure.AI;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.BodyMetrics.Infrastructure.Configurations;

public class BodyFatEstimationUsageConfiguration : IEntityTypeConfiguration<BodyFatEstimationUsageEntity>
{
    public void Configure(EntityTypeBuilder<BodyFatEstimationUsageEntity> builder)
    {
        builder.ToTable("bodymetrics_BodyFatEstimationUsages");
        builder.HasKey(u => u.Id);
        builder.Property(u => u.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(u => u.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(u => u.RequestedAtUtc).HasColumnName("RequestedAtUtc").IsRequired();
        builder.Property(u => u.Model).HasColumnName("Model").HasMaxLength(64).IsRequired();
        builder.Property(u => u.Succeeded).HasColumnName("Succeeded").IsRequired();
        builder.Property(u => u.Estimable).HasColumnName("Estimable").IsRequired();
        builder.Property(u => u.InputTokens).HasColumnName("InputTokens");
        builder.Property(u => u.OutputTokens).HasColumnName("OutputTokens");

        builder.HasIndex(u => new { u.UserId, u.RequestedAtUtc }).HasDatabaseName("Ix_BodyFatEstimationUsages_UserId_RequestedAtUtc");
        builder.HasIndex(u => u.RequestedAtUtc).HasDatabaseName("Ix_BodyFatEstimationUsages_RequestedAtUtc");
    }
}
