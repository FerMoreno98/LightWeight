using LightWeight.Auth.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace LightWeight.Auth.Infrastructure.Configurations;

public sealed class PersonalAccessTokenConfiguration : IEntityTypeConfiguration<PersonalAccessToken>
{
    public void Configure(EntityTypeBuilder<PersonalAccessToken> builder)
    {
        builder.ToTable("auth_PersonalAccessTokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(t => t.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(t => t.Name).HasColumnName("Name").HasMaxLength(PersonalAccessToken.MaxNameLength).IsRequired();
        builder.Property(t => t.TokenPrefix).HasColumnName("TokenPrefix").HasMaxLength(20).IsRequired();
        builder.Property(t => t.TokenHash).HasColumnName("TokenHash").HasMaxLength(64).IsRequired();
        builder.Property(t => t.Scopes).HasColumnName("Scopes").HasMaxLength(200).IsRequired();
        builder.Property(t => t.CreatedAt).HasColumnName("CreatedAt").IsRequired();
        builder.Property(t => t.ExpiresAt).HasColumnName("ExpiresAt");
        builder.Property(t => t.LastUsedAt).HasColumnName("LastUsedAt");
        builder.Property(t => t.RevokedAt).HasColumnName("RevokedAt");

        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.UserId);
    }
}
