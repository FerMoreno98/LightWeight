using LightWeight.Auth.Domain.Exceptions;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Auth.Domain.Aggregates;

/// <summary>
/// Rotating OAuth 2.1 refresh token issued to a public MCP client (Claude.ai, ChatGPT, etc.).
/// All rotations of a single user authorization share a <see cref="FamilyId"/> so reuse detection
/// or user disconnect revokes the whole family at once.
/// </summary>
public sealed class OAuthRefreshToken : AggregateRoot<Guid>
{
    public const string TokenPrefix = "lw_ort_";
    public const int ExpectedPlainTokenLength = 50; // "lw_ort_" (7) + Base64Url(32 bytes) (43)
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(90);
    /// <summary>
    /// Short grace window after rotation during which a duplicate concurrent refresh is rejected
    /// without revoking the freshly rotated sibling token; replays after this window revoke the family.
    /// </summary>
    public static readonly TimeSpan RotationGraceWindow = TimeSpan.FromSeconds(10);

    // EF Core materialization constructor
    private OAuthRefreshToken() : base(Guid.Empty)
    {
        TokenHash = string.Empty;
        ClientId = string.Empty;
        ClientName = string.Empty;
        Scopes = string.Empty;
        Resource = string.Empty;
    }

    private OAuthRefreshToken
    (
        Guid id,
        Guid familyId,
        string tokenHash,
        string clientId,
        string clientName,
        Guid userId,
        string scopes,
        string resource,
        DateTime createdAt,
        DateTime expiresAt
    ) : base(id)
    {
        FamilyId = familyId;
        TokenHash = tokenHash;
        ClientId = clientId;
        ClientName = clientName;
        UserId = userId;
        Scopes = scopes;
        Resource = resource;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid FamilyId { get; private set; }
    public string TokenHash { get; private set; }
    public string ClientId { get; private set; }
    public string ClientName { get; private set; }
    public Guid UserId { get; private set; }
    public string Scopes { get; private set; }
    public string Resource { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? LastUsedAt { get; private set; }
    public DateTime? RotatedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt is not null;
    public bool IsRotated => RotatedAt is not null;

    public bool IsActive(DateTime now)
        => !IsRevoked && !IsRotated && ExpiresAt > now;

    public bool IsReplayOutsideGraceWindow(DateTime now)
        => RotatedAt is { } rotated && (now - rotated) > RotationGraceWindow;

    public string[] GetScopes()
        => string.IsNullOrWhiteSpace(Scopes)
            ? []
            : Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public static OAuthRefreshToken CreateInitial
    (
        Guid familyId,
        string tokenHash,
        string clientId,
        string clientName,
        Guid userId,
        IReadOnlyCollection<string> scopes,
        string resource,
        DateTime now
    )
    {
        if (familyId == Guid.Empty)
            throw new OAuthProtocolException("server_error", "Token family ID is required");
        if (string.IsNullOrWhiteSpace(tokenHash))
            throw new OAuthProtocolException("server_error", "Token hash is required");
        if (string.IsNullOrWhiteSpace(clientId) || string.IsNullOrWhiteSpace(clientName))
            throw new OAuthProtocolException("invalid_client", "Client metadata is required");
        if (userId == Guid.Empty)
            throw new OAuthProtocolException("invalid_request", "User ID is required");
        if (scopes is null || scopes.Count == 0)
            throw new OAuthProtocolException("invalid_scope", "At least one scope is required");
        if (string.IsNullOrWhiteSpace(resource))
            throw new OAuthProtocolException("invalid_target", "Resource is required");

        string normalizedScopes = string.Join(' ', scopes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

        return new OAuthRefreshToken
        (
            Guid.CreateVersion7(),
            familyId,
            tokenHash,
            clientId,
            clientName,
            userId,
            normalizedScopes,
            resource,
            now,
            now.Add(Lifetime)
        );
    }

    public OAuthRefreshToken Rotate(string newTokenHash, DateTime now)
    {
        if (!IsActive(now))
            throw new OAuthProtocolException("invalid_grant", "Refresh token is no longer active");
        if (string.IsNullOrWhiteSpace(newTokenHash))
            throw new OAuthProtocolException("server_error", "New token hash is required");

        RotatedAt = now;
        LastUsedAt = now;

        return new OAuthRefreshToken
        (
            Guid.CreateVersion7(),
            FamilyId,
            newTokenHash,
            ClientId,
            ClientName,
            UserId,
            Scopes,
            Resource,
            now,
            now.Add(Lifetime)
        );
    }

    public void Revoke(DateTime now)
    {
        if (RevokedAt is null)
            RevokedAt = now;
    }

    public static bool HasValidPlainTokenFormat(string? plainToken)
    {
        if (string.IsNullOrEmpty(plainToken)
            || plainToken.Length != ExpectedPlainTokenLength
            || !plainToken.StartsWith(TokenPrefix, StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = TokenPrefix.Length; i < plainToken.Length; i++)
        {
            char c = plainToken[i];
            bool valid = (c >= 'A' && c <= 'Z')
                || (c >= 'a' && c <= 'z')
                || (c >= '0' && c <= '9')
                || c is '-' or '_';
            if (!valid)
                return false;
        }

        return true;
    }
}
