using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.OAuth.RevokeOAuthToken;

public sealed class RevokeOAuthTokenCommandHandler : ICommandHandler<RevokeOAuthTokenCommand>
{
    private readonly IOAuthRefreshTokenRepository _refreshTokens;
    private readonly IOAuthTokenService _tokenService;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RevokeOAuthTokenCommandHandler
    (
        IOAuthRefreshTokenRepository refreshTokens,
        IOAuthTokenService tokenService,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _refreshTokens = refreshTokens;
        _tokenService = tokenService;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task HandleAsync(RevokeOAuthTokenCommand command, CancellationToken cancellationToken = default)
    {
        // RFC 7009 §2.2: invalid or unknown tokens succeed silently
        if (!OAuthRefreshToken.HasValidPlainTokenFormat(command.Token))
            return;

        string hash = _tokenService.HashSecret(command.Token);
        OAuthRefreshToken? token = await _refreshTokens.GetByTokenHashAsync(hash, cancellationToken);
        if (token is null)
            return;

        if (!string.IsNullOrWhiteSpace(command.ClientId)
            && !string.Equals(token.ClientId, command.ClientId, StringComparison.Ordinal))
        {
            return;
        }

        DateTime now = _clock.UtcNow;
        List<OAuthRefreshToken> family = await _refreshTokens.GetByFamilyIdAsync(token.FamilyId, cancellationToken);
        foreach (OAuthRefreshToken member in family)
            member.Revoke(now);

        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
