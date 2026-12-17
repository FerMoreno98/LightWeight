using LightWeight.Auth.Domain.Exceptions;
using LightWeight.shared.BuildingBlocks;

namespace LightWeight.Auth.Domain.Aggregates;

/// <summary>
/// Long-lived, revocable bearer token created by a user for external clients (such as an MCP client).
/// Separate aggregate root from <see cref="User"/> so incoming requests can look up a token in O(1)
/// by its SHA-256 hash without loading the user's devices or OTP codes.
/// </summary>
public sealed class PersonalAccessToken : AggregateRoot<Guid>
{
    public const string TokenPrefixMarker = "lw_pat_";
    public const int ExpectedPlainTokenLength = 50; // "lw_pat_" (7) + Base64Url(32 bytes) (43)
    public const string McpReadScope = "mcp:read";
    public const int MaxNameLength = 60;
    public const int MaxActiveTokensPerUser = 10;
    public static readonly TimeSpan LastUsedUpdateInterval = TimeSpan.FromMinutes(5);

    private static readonly HashSet<string> AllowedScopes = new(StringComparer.Ordinal) { McpReadScope };

    // EF Core materialization constructor
    private PersonalAccessToken() : base(Guid.Empty)
    {
        Name = string.Empty;
        TokenPrefix = string.Empty;
        TokenHash = string.Empty;
        Scopes = string.Empty;
    }

    private PersonalAccessToken
    (
        Guid id,
        Guid userId,
        string name,
        string tokenPrefix,
        string tokenHash,
        string scopes,
        DateTime createdAt,
        DateTime? expiresAt
    ) : base(id)
    {
        UserId = userId;
        Name = name;
        TokenPrefix = tokenPrefix;
        TokenHash = tokenHash;
        Scopes = scopes;
        CreatedAt = createdAt;
        ExpiresAt = expiresAt;
    }

    public Guid UserId { get; private set; }
    public string Name { get; private set; }
    /// <summary>Non-secret leading characters shown in the UI so the user can identify the token</summary>
    public string TokenPrefix { get; private set; }
    /// <summary>Uppercase hex SHA-256 hash of the plain token (64 characters, unique)</summary>
    public string TokenHash { get; private set; }
    /// <summary>Space-separated granted scopes (e.g. "mcp:read")</summary>
    public string Scopes { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? ExpiresAt { get; private set; }
    public DateTime? LastUsedAt { get; private set; }
    public DateTime? RevokedAt { get; private set; }

    public bool IsRevoked => RevokedAt is not null;

    public static PersonalAccessToken Create
    (
        Guid userId,
        string name,
        string tokenPrefix,
        string tokenHash,
        IReadOnlyCollection<string> scopes,
        DateTime now,
        DateTime? expiresAt,
        int activeTokensCount
    )
    {
        if (userId == Guid.Empty)
            throw new PersonalAccessTokenUserRequiredException();

        string trimmedName = name?.Trim() ?? string.Empty;
        if (string.IsNullOrEmpty(trimmedName) || trimmedName.Length > MaxNameLength)
            throw new PersonalAccessTokenNameInvalidException();

        if (string.IsNullOrWhiteSpace(tokenPrefix) || string.IsNullOrWhiteSpace(tokenHash))
            throw new PersonalAccessTokenSecretInvalidException();

        if (scopes is null || scopes.Count == 0 || scopes.Any(s => !AllowedScopes.Contains(s)))
            throw new PersonalAccessTokenScopeInvalidException();

        if (expiresAt is { } expiry && expiry <= now)
            throw new PersonalAccessTokenExpirationInvalidException();

        if (activeTokensCount >= MaxActiveTokensPerUser)
            throw new PersonalAccessTokenLimitReachedException();

        string normalizedScopes = string.Join(' ', scopes.Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal));

        return new PersonalAccessToken
        (
            Guid.CreateVersion7(),
            userId,
            trimmedName,
            tokenPrefix,
            tokenHash,
            normalizedScopes,
            now,
            expiresAt
        );
    }

    public bool IsActive(DateTime now)
        => !IsRevoked && (ExpiresAt is null || ExpiresAt > now);

    /// <summary>Fast format check before hashing or querying the database</summary>
    public static bool HasValidPlainFormat(string? plainToken)
    {
        if (string.IsNullOrEmpty(plainToken)
            || plainToken.Length != ExpectedPlainTokenLength
            || !plainToken.StartsWith(TokenPrefixMarker, StringComparison.Ordinal))
        {
            return false;
        }

        for (int i = TokenPrefixMarker.Length; i < plainToken.Length; i++)
        {
            char c = plainToken[i];
            bool valid = (c >= 'A' && c <= 'Z')
                || (c >= 'a' && c <= 'z')
                || (c >= '0' && c <= '9')
                || c == '-'
                || c == '_';
            if (!valid)
                return false;
        }

        return true;
    }

    public string[] GetScopes()
        => string.IsNullOrWhiteSpace(Scopes)
            ? []
            : Scopes.Split(' ', StringSplitOptions.RemoveEmptyEntries);

    public void Revoke(DateTime now)
    {
        if (IsRevoked)
            throw new PersonalAccessTokenAlreadyRevokedException();
        RevokedAt = now;
    }

    /// <summary>
    /// Records usage of the token when active, throttled by <see cref="LastUsedUpdateInterval"/>
    /// to avoid a database write on every consecutive MCP tool call
    /// </summary>
    /// <returns>True when <see cref="LastUsedAt"/> was updated and needs to be persisted</returns>
    public bool MarkUsed(DateTime now)
    {
        if (!IsActive(now))
            return false;

        if (LastUsedAt is null || now - LastUsedAt.Value >= LastUsedUpdateInterval)
        {
            LastUsedAt = now;
            return true;
        }

        return false;
    }
}
