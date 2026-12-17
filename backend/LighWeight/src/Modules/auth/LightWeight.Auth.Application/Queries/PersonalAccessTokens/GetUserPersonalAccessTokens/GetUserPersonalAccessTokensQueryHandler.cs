using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Queries.PersonalAccessTokens.GetUserPersonalAccessTokens;

public sealed class GetUserPersonalAccessTokensQueryHandler
    : IQueryHandler<GetUserPersonalAccessTokensQuery, List<PersonalAccessTokenSummary>>
{
    private readonly IPersonalAccessTokenRepository _repository;
    private readonly IClock _clock;

    public GetUserPersonalAccessTokensQueryHandler(IPersonalAccessTokenRepository repository, IClock clock)
    {
        _repository = repository;
        _clock = clock;
    }

    public async Task<List<PersonalAccessTokenSummary>> HandleAsync
    (
        GetUserPersonalAccessTokensQuery query,
        CancellationToken ct = default
    )
    {
        if (query.UserId == Guid.Empty)
            throw new ArgumentException("The user is required", nameof(query));

        DateTime now = _clock.UtcNow;
        List<PersonalAccessToken> tokens = await _repository.GetByUserIdAsync(query.UserId, ct);

        return tokens
            .OrderByDescending(t => t.CreatedAt)
            .Select(t => new PersonalAccessTokenSummary
            (
                t.Id,
                t.Name,
                t.TokenPrefix,
                t.GetScopes(),
                t.CreatedAt,
                t.ExpiresAt,
                t.LastUsedAt,
                t.RevokedAt,
                t.IsActive(now)
            ))
            .ToList();
    }
}
