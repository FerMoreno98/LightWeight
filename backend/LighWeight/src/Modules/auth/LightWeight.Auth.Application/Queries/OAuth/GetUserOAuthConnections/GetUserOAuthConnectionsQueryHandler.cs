using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Queries.OAuth.GetUserOAuthConnections;

public sealed class GetUserOAuthConnectionsQueryHandler
    : IQueryHandler<GetUserOAuthConnectionsQuery, List<UserOAuthConnectionSummary>>
{
    private readonly IOAuthRefreshTokenRepository _refreshTokens;
    private readonly IClock _clock;

    public GetUserOAuthConnectionsQueryHandler(IOAuthRefreshTokenRepository refreshTokens, IClock clock)
    {
        _refreshTokens = refreshTokens;
        _clock = clock;
    }

    public async Task<List<UserOAuthConnectionSummary>> HandleAsync
    (
        GetUserOAuthConnectionsQuery query,
        CancellationToken ct = default
    )
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        List<OAuthRefreshToken> active = await _refreshTokens.GetActiveByUserIdAsync(query.UserId, _clock.UtcNow, ct);

        return active
            .GroupBy(t => t.FamilyId)
            .Select(group =>
            {
                OAuthRefreshToken latest = group.OrderByDescending(t => t.CreatedAt).First();
                return new UserOAuthConnectionSummary
                (
                    group.Key,
                    latest.ClientId,
                    latest.ClientName,
                    latest.GetScopes(),
                    latest.CreatedAt,
                    latest.ExpiresAt
                );
            })
            .OrderByDescending(c => c.ConnectedAt)
            .ToList();
    }
}
