using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Queries.PersonalAccessTokens.GetUserPersonalAccessTokens;

public sealed record GetUserPersonalAccessTokensQuery(Guid UserId) : IQuery<List<PersonalAccessTokenSummary>>;

public sealed record PersonalAccessTokenSummary
(
    Guid Id,
    string Name,
    string TokenPrefix,
    string[] Scopes,
    DateTime CreatedAt,
    DateTime? ExpiresAt,
    DateTime? LastUsedAt,
    DateTime? RevokedAt,
    bool IsActive
);
