using LightWeight.BodyMetrics.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.BodyMetrics.Infrastructure.Configurations;

public class BodyFatMeasurementConfiguration : IEntityTypeConfiguration<BodyFatMeasurement>
{
    public void Configure(EntityTypeBuilder<BodyFatMeasurement> builder)
    {
        builder.ToTable("bodymetrics_BodyFatMeasurements");
        builder.HasKey(b => b.Id);
        builder.Property(b => b.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(b => b.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(b => b.Percentage).HasColumnName("Percentage").HasColumnType("decimal(5,2)").IsRequired();
        builder.Property(b => b.Source).HasColumnName("Source").HasConversion<string>().HasMaxLength(32).IsRequired();
        builder.Property(b => b.MinPercentage).HasColumnName("MinPercentage").HasColumnType("decimal(5,2)");
        builder.Property(b => b.MaxPercentage).HasColumnName("MaxPercentage").HasColumnType("decimal(5,2)");
        builder.Property(b => b.ReliabilityScore).HasColumnName("ReliabilityScore");
        builder.Property(b => b.Notes).HasColumnName("Notes").HasMaxLength(BodyFatMeasurement.MaxNotesLength);
        builder.Property(b => b.MeasuredAt).HasColumnName("MeasuredAt").IsRequired();

        // The history of a user is always read by date
        builder.HasIndex(b => new { b.UserId, b.MeasuredAt }).HasDatabaseName("Ix_BodyFatMeasurements_UserId_MeasuredAt");
        builder.Ignore(b => b.DomainEvents);
    }
}
