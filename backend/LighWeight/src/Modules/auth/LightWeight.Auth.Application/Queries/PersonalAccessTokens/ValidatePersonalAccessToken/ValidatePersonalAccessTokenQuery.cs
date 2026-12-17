using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Queries.PersonalAccessTokens.ValidatePersonalAccessToken;

/// <summary>
/// Validates an incoming bearer PAT by its SHA-256 hash and updates LastUsedAt when due.
/// Returns null when the token is missing, malformed, unknown, revoked or expired
/// </summary>
public sealed record ValidatePersonalAccessTokenQuery(string PlainToken) : IQuery<ValidatedPersonalAccessTokenResult?>;

public sealed record ValidatedPersonalAccessTokenResult(Guid UserId, string[] Scopes);
