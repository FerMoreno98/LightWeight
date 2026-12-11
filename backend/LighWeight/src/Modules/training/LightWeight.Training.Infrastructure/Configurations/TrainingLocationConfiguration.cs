using LightWeight.Training.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.Training.Infrastructure.Configurations;

public class TrainingLocationConfiguration : IEntityTypeConfiguration<TrainingLocation>
{
    public void Configure(EntityTypeBuilder<TrainingLocation> builder)
    {
        builder.ToTable("training_Locations");
        builder.HasKey(l => l.Id);
        builder.Property(l => l.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(l => l.UserId).HasColumnName("UserId").IsRequired();
        builder.HasIndex(l => l.UserId).HasDatabaseName("Ix_TrainingLocation_UserId");
        builder.Property(l => l.Name).HasColumnName("Name").HasMaxLength(100).IsRequired();
        builder.Property(l => l.IsDeleted).HasColumnName("IsDeleted").HasDefaultValue(false).IsRequired();
        builder.Property(l => l.DeletedAt).HasColumnName("DeletedAt");
        builder.Ignore(l => l.DomainEvents);

        // Soft deleted locations are hidden by default; history queries use IgnoreQueryFilters()
        builder.HasQueryFilter(l => !l.IsDeleted);
    }
}
