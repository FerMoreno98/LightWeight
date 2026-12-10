using LightWeight.BodyMetrics.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.BodyMetrics.Infrastructure.Configurations;

public class ProgressPhotoConfiguration : IEntityTypeConfiguration<ProgressPhoto>
{
    public void Configure(EntityTypeBuilder<ProgressPhoto> builder)
    {
        builder.ToTable("bodymetrics_ProgressPhotos");
        builder.HasKey(p => p.Id);
        builder.Property(p => p.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(p => p.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(p => p.TakenAt).HasColumnName("TakenAt").IsRequired();
        builder.Property(p => p.Pose).HasColumnName("Pose").HasConversion<string>().HasMaxLength(16).IsRequired();
        builder.Property(p => p.StorageKey).HasColumnName("StorageKey").HasMaxLength(128).IsRequired();
        builder.Property(p => p.ThumbSize).HasColumnName("ThumbSize").IsRequired();
        builder.Property(p => p.ViewSize).HasColumnName("ViewSize").IsRequired();
        builder.Property(p => p.UploadedAt).HasColumnName("UploadedAt").IsRequired();

        builder.HasIndex(p => new { p.UserId, p.TakenAt }).HasDatabaseName("Ix_ProgressPhotos_UserId_TakenAt");
        builder.HasIndex(p => p.StorageKey).IsUnique().HasDatabaseName("Ux_ProgressPhotos_StorageKey");
        builder.Ignore(p => p.DomainEvents);
    }
}
