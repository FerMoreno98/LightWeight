using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Queries.OAuth.GetUserOAuthConnections;

public sealed record GetUserOAuthConnectionsQuery(Guid UserId) : IQuery<List<UserOAuthConnectionSummary>>;

public sealed record UserOAuthConnectionSummary
(
    Guid FamilyId,
    string ClientId,
    string ClientName,
    string[] Scopes,
    DateTime ConnectedAt,
    DateTime ExpiresAt
);
