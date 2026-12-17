using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Queries.PersonalAccessTokens.ValidatePersonalAccessToken;

public sealed class ValidatePersonalAccessTokenQueryHandler
    : IQueryHandler<ValidatePersonalAccessTokenQuery, ValidatedPersonalAccessTokenResult?>
{
    private readonly IPersonalAccessTokenRepository _repository;
    private readonly IPersonalAccessTokenGenerator _generator;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ValidatePersonalAccessTokenQueryHandler
    (
        IPersonalAccessTokenRepository repository,
        IPersonalAccessTokenGenerator generator,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _repository = repository;
        _generator = generator;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ValidatedPersonalAccessTokenResult?> HandleAsync
    (
        ValidatePersonalAccessTokenQuery query,
        CancellationToken ct = default
    )
    {
        if (!PersonalAccessToken.HasValidPlainFormat(query.PlainToken))
        {
            return null;
        }

        string hash = _generator.Hash(query.PlainToken);
        PersonalAccessToken? token = await _repository.GetByHashAsync(hash, ct);
        DateTime now = _clock.UtcNow;

        if (token is null || !token.IsActive(now))
            return null;

        if (token.MarkUsed(now))
            await _unitOfWork.SaveChangesAsync(ct);

        return new ValidatedPersonalAccessTokenResult(token.UserId, token.GetScopes());
    }
}
