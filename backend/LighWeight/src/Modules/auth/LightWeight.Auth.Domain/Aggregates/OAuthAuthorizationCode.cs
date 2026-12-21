using LightWeight.Auth.Domain.Exceptions;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Auth.Domain.Aggregates;

/// <summary>
/// Single-use, short-lived (2 min) OAuth 2.1 authorization code bound to client, user, redirect_uri,
/// PKCE S256 challenge, resource URI and scopes. Stored only as its SHA-256 hash.
/// </summary>
public sealed class OAuthAuthorizationCode : AggregateRoot<Guid>
{
    public const string CodePrefix = "lw_oac_";
    public const int ExpectedPlainCodeLength = 50; // "lw_oac_" (7) + Base64Url(32 bytes) (43)
    public const string RequiredCodeChallengeMethod = "S256";
    public const int MinCodeChallengeLength = 43;
    public const int MaxCodeChallengeLength = 128;
    public const int MinCodeVerifierLength = 43;
    public const int MaxCodeVerifierLength = 128;
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(2);

    private static readonly HashSet<string> AllowedScopes = new(StringComparer.Ordinal)
    {
        PersonalAccessToken.McpReadScope
    };

    // EF Core materialization constructor
    private OAuthAuthorizationCode() : base(Guid.Empty)
    {
        CodeHash = string.Empty;
        ClientId = string.Empty;
        RedirectUri = string.Empty;
        CodeChallenge = string.Empty;
        Resource = string.Empty;
        Scopes = string.Empty;
    }

    private OAuthAuthorizationCode
    (
        Guid id,
        Guid familyId,
        string codeHash,
        string clientId,
        Guid userId,
        string redirectUri,
        string codeChallenge,
        string resource,
        string scopes,
        DateTime createdAt,
        DateTime expiresAt
    ) : base(id)
    {
        FamilyId = familyId;
        CodeHash = codeHash;
        ClientId = clientId;
        UserId = userId;
        RedirectUri = redirectUri;
        CodeChallenge = codeChallenge;
        Resource = resource;
        Scopes = scopes;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    /// <summary>Token family ID assigned if/when this code is exchanged, enabling revocation on replay</summary>
    public Guid FamilyId { get; private set; }
    public string CodeHash { get; private set; }
    public string ClientId { get; private set; }
    public Guid UserId { get; private set; }
    public string RedirectUri { get; private set; }
    public string CodeChallenge { get; private set; }
    public string Resource { get; private set; }
    public string Scopes { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime ExpiresAt { get; private set; }
    public DateTime? UsedAt { get; private set; }

    public bool IsUsed => UsedAt is not null;

    public bool IsExpired(DateTime now) => ExpiresAt <= now;

    public string[] GetScopes()
        => string.IsNullOrWhiteSpace(Scopes)
            ? []
            : Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public static OAuthAuthorizationCode Issue
    (
        string codeHash,
        string clientId,
        Guid userId,
        string redirectUri,
        string codeChallenge,
        string resource,
        IReadOnlyCollection<string> scopes,
        DateTime now
    )
    {
        if (string.IsNullOrWhiteSpace(codeHash))
            throw new OAuthProtocolException("server_error", "Code hash is required");
        if (string.IsNullOrWhiteSpace(clientId))
            throw new OAuthProtocolException("invalid_client", "Client ID is required");
        if (userId == Guid.Empty)
            throw new OAuthProtocolException("invalid_request", "Authenticated user is required");
        if (string.IsNullOrWhiteSpace(redirectUri))
            throw new OAuthProtocolException("invalid_request", "Redirect URI is required");
        if (!HasValidCodeChallengeFormat(codeChallenge))
            throw new OAuthProtocolException("invalid_request", "PKCE S256 code_challenge is invalid");
        if (string.IsNullOrWhiteSpace(resource))
            throw new OAuthProtocolException("invalid_target", "Resource indicator is required");
        if (scopes is null || scopes.Count == 0 || scopes.Any(s => !AllowedScopes.Contains(s)))
            throw new OAuthProtocolException("invalid_scope", "Requested scope is not supported");

        string normalizedScopes = string.Join(' ', scopes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

        return new OAuthAuthorizationCode
        (
            Guid.CreateVersion7(),
            Guid.CreateVersion7(),
            codeHash,
            clientId,
            userId,
            redirectUri,
            codeChallenge,
            resource,
            normalizedScopes,
            now,
            now.Add(Lifetime)
        );
    }

    public void MarkUsed(DateTime now)
    {
        if (IsUsed)
            throw new OAuthProtocolException("invalid_grant", "Authorization code has already been used");
        UsedAt = now;
    }

    public static bool HasValidPlainCodeFormat(string? plainCode)
    {
        if (string.IsNullOrEmpty(plainCode)
            || plainCode.Length != ExpectedPlainCodeLength
            || !plainCode.StartsWith(CodePrefix, StringComparison.Ordinal))
        {
            return false;
        }

        return IsBase64UrlChars(plainCode.AsSpan(CodePrefix.Length));
    }

    public static bool HasValidCodeChallengeFormat(string? challenge)
        => !string.IsNullOrEmpty(challenge)
           && challenge.Length is >= MinCodeChallengeLength and <= MaxCodeChallengeLength
           && IsBase64UrlChars(challenge.AsSpan());

    /// <summary>RFC 7636 §4.1 unreserved character set: ALPHA / DIGIT / "-" / "." / "_" / "~"</summary>
    public static bool HasValidCodeVerifierFormat(string? verifier)
    {
        if (string.IsNullOrEmpty(verifier)
            || verifier.Length is < MinCodeVerifierLength or > MaxCodeVerifierLength)
        {
            return false;
        }

        foreach (char c in verifier)
        {
            bool valid = (c >= 'A' && c <= 'Z')
                || (c >= 'a' && c <= 'z')
                || (c >= '0' && c <= '9')
                || c is '-' or '.' or '_' or '~';
            if (!valid)
                return false;
        }

        return true;
    }

    private static bool IsBase64UrlChars(ReadOnlySpan<char> span)
    {
        foreach (char c in span)
        {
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
