using LightWeight.Auth.Application.Exceptions;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.OAuth.RevokeUserOAuthConnection;

public sealed class RevokeUserOAuthConnectionCommandHandler : ICommandHandler<RevokeUserOAuthConnectionCommand>
{
    private readonly IOAuthRefreshTokenRepository _refreshTokens;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RevokeUserOAuthConnectionCommandHandler
    (
        IOAuthRefreshTokenRepository refreshTokens,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _refreshTokens = refreshTokens;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task HandleAsync(RevokeUserOAuthConnectionCommand command, CancellationToken cancellationToken = default)
    {
        List<OAuthRefreshToken> family = await _refreshTokens.GetByFamilyIdForUserAsync(command.FamilyId, command.UserId, cancellationToken);
        if (family.Count == 0)
            throw new OAuthConnectionNotFoundException();

        DateTime now = _clock.UtcNow;
        foreach (OAuthRefreshToken token in family)
            token.Revoke(now);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
