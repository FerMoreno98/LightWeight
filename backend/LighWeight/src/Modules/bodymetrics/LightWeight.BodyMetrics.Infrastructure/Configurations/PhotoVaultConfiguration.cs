using LightWeight.BodyMetrics.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.BodyMetrics.Infrastructure.Configurations;

public class PhotoVaultConfiguration : IEntityTypeConfiguration<PhotoVault>
{
    public void Configure(EntityTypeBuilder<PhotoVault> builder)
    {
        builder.ToTable("bodymetrics_PhotoVaults");
        builder.HasKey(v => v.Id);
        builder.Property(v => v.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(v => v.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(v => v.Salt).HasColumnName("Salt").HasColumnType("bytea").HasMaxLength(32).IsRequired();
        builder.Property(v => v.Iterations).HasColumnName("Iterations").IsRequired();
        builder.Property(v => v.WrappedKey).HasColumnName("WrappedKey").HasColumnType("bytea").HasMaxLength(256).IsRequired();
        builder.Property(v => v.CreatedAt).HasColumnName("CreatedAt").IsRequired();
        builder.Property(v => v.UpdatedAt).HasColumnName("UpdatedAt").IsRequired();

        builder.HasIndex(v => v.UserId).IsUnique().HasDatabaseName("Ux_PhotoVaults_UserId");
        builder.Ignore(v => v.DomainEvents);
    }
}
