using System.Text.Json;
using LightWeight.Auth.Domain.Aggregates;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace LightWeight.Auth.Infrastructure.Configurations;

public sealed class OAuthClientConfiguration : IEntityTypeConfiguration<OAuthClient>
{
    public void Configure(EntityTypeBuilder<OAuthClient> builder)
    {
        builder.ToTable("auth_OAuthClients");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(c => c.ClientId).HasColumnName("ClientId").HasMaxLength(64).IsRequired();
        builder.Property(c => c.ClientName).HasColumnName("ClientName").HasMaxLength(OAuthClient.MaxClientNameLength).IsRequired();
        builder.Property(c => c.CreatedAt).HasColumnName("CreatedAt").IsRequired();

        var converter = new ValueConverter<List<string>, string>(
            v => JsonSerializer.Serialize(v, (JsonSerializerOptions?)null),
            v => JsonSerializer.Deserialize<List<string>>(v, (JsonSerializerOptions?)null) ?? new List<string>());
        var comparer = new ValueComparer<List<string>>(
            (a, b) => a != null && b != null && a.SequenceEqual(b),
            v => v.Aggregate(0, (h, item) => HashCode.Combine(h, item.GetHashCode())),
            v => v.ToList());

        builder.Ignore(c => c.RedirectUris);
        builder.Property<List<string>>("_redirectUris")
            .HasColumnName("RedirectUris")
            .HasConversion(converter)
            .Metadata.SetValueComparer(comparer);

        builder.HasIndex(c => c.ClientId).IsUnique();
    }
}

public sealed class OAuthAuthorizationCodeConfiguration : IEntityTypeConfiguration<OAuthAuthorizationCode>
{
    public void Configure(EntityTypeBuilder<OAuthAuthorizationCode> builder)
    {
        builder.ToTable("auth_OAuthAuthorizationCodes");
        builder.HasKey(c => c.Id);
        builder.Property(c => c.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(c => c.FamilyId).HasColumnName("FamilyId").IsRequired();
        builder.Property(c => c.CodeHash).HasColumnName("CodeHash").HasMaxLength(64).IsRequired();
        builder.Property(c => c.ClientId).HasColumnName("ClientId").HasMaxLength(64).IsRequired();
        builder.Property(c => c.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(c => c.RedirectUri).HasColumnName("RedirectUri").HasMaxLength(OAuthClient.MaxRedirectUriLength).IsRequired();
        builder.Property(c => c.CodeChallenge).HasColumnName("CodeChallenge").HasMaxLength(OAuthAuthorizationCode.MaxCodeChallengeLength).IsRequired();
        builder.Property(c => c.Resource).HasColumnName("Resource").HasMaxLength(256).IsRequired();
        builder.Property(c => c.Scopes).HasColumnName("Scopes").HasMaxLength(200).IsRequired();
        builder.Property(c => c.CreatedAt).HasColumnName("CreatedAt").IsRequired();
        builder.Property(c => c.ExpiresAt).HasColumnName("ExpiresAt").IsRequired();
        builder.Property(c => c.UsedAt).HasColumnName("UsedAt").IsConcurrencyToken();

        builder.HasIndex(c => c.CodeHash).IsUnique();
    }
}

public sealed class OAuthRefreshTokenConfiguration : IEntityTypeConfiguration<OAuthRefreshToken>
{
    public void Configure(EntityTypeBuilder<OAuthRefreshToken> builder)
    {
        builder.ToTable("auth_OAuthRefreshTokens");
        builder.HasKey(t => t.Id);
        builder.Property(t => t.Id).HasColumnName("Id").ValueGeneratedNever();
        builder.Property(t => t.FamilyId).HasColumnName("FamilyId").IsRequired();
        builder.Property(t => t.TokenHash).HasColumnName("TokenHash").HasMaxLength(64).IsRequired();
        builder.Property(t => t.ClientId).HasColumnName("ClientId").HasMaxLength(64).IsRequired();
        builder.Property(t => t.ClientName).HasColumnName("ClientName").HasMaxLength(OAuthClient.MaxClientNameLength).IsRequired();
        builder.Property(t => t.UserId).HasColumnName("UserId").IsRequired();
        builder.Property(t => t.Scopes).HasColumnName("Scopes").HasMaxLength(200).IsRequired();
        builder.Property(t => t.Resource).HasColumnName("Resource").HasMaxLength(256).IsRequired();
        builder.Property(t => t.CreatedAt).HasColumnName("CreatedAt").IsRequired();
        builder.Property(t => t.ExpiresAt).HasColumnName("ExpiresAt").IsRequired();
        builder.Property(t => t.LastUsedAt).HasColumnName("LastUsedAt");
        builder.Property(t => t.RotatedAt).HasColumnName("RotatedAt").IsConcurrencyToken();
        builder.Property(t => t.RevokedAt).HasColumnName("RevokedAt").IsConcurrencyToken();

        builder.HasIndex(t => t.TokenHash).IsUnique();
        builder.HasIndex(t => t.FamilyId);
        builder.HasIndex(t => t.UserId);
    }
}
