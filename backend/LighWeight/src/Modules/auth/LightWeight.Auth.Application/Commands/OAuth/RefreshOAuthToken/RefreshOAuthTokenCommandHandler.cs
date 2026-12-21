using LightWeight.Auth.Application.Commands.OAuth.ExchangeOAuthCode;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.OAuth.RefreshOAuthToken;

public sealed class RefreshOAuthTokenCommandHandler
    : ICommandHandler<RefreshOAuthTokenCommand, OAuthTokenResult>
{
    private readonly IOAuthRefreshTokenRepository _refreshTokens;
    private readonly IOAuthTokenService _tokenService;
    private readonly IOAuthSettings _settings;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RefreshOAuthTokenCommandHandler
    (
        IOAuthRefreshTokenRepository refreshTokens,
        IOAuthTokenService tokenService,
        IOAuthSettings settings,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _refreshTokens = refreshTokens;
        _tokenService = tokenService;
        _settings = settings;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<OAuthTokenResult> HandleAsync
    (
        RefreshOAuthTokenCommand command,
        CancellationToken cancellationToken = default
    )
    {
        if (!OAuthRefreshToken.HasValidPlainTokenFormat(command.RefreshToken)
            || string.IsNullOrWhiteSpace(command.ClientId))
        {
            throw new OAuthProtocolException("invalid_grant", "Invalid refresh token");
        }

        string tokenHash = _tokenService.HashSecret(command.RefreshToken);
        OAuthRefreshToken? current = await _refreshTokens.GetByTokenHashAsync(tokenHash, cancellationToken);
        if (current is null || !string.Equals(current.ClientId, command.ClientId, StringComparison.Ordinal))
            throw new OAuthProtocolException("invalid_grant", "Invalid refresh token");

        DateTime now = _clock.UtcNow;

        if (current.IsRevoked)
            throw new OAuthProtocolException("invalid_grant", "Refresh token has been revoked");

        if (current.IsRotated)
        {
            // Outside the short concurrency grace window, reusing a rotated token indicates theft: revoke the whole family
            if (current.IsReplayOutsideGraceWindow(now))
            {
                List<OAuthRefreshToken> family = await _refreshTokens.GetByFamilyIdAsync(current.FamilyId, cancellationToken);
                foreach (OAuthRefreshToken member in family)
                    member.Revoke(now);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            throw new OAuthProtocolException("invalid_grant", "Refresh token has already been rotated");
        }

        if (!current.IsActive(now))
            throw new OAuthProtocolException("invalid_grant", "Refresh token has expired");

        if (!string.IsNullOrWhiteSpace(command.Resource))
        {
            string normalizedResource = OAuthRequestRules.ValidateAndNormalizeResource(command.Resource, _settings.McpResourceUri);
            if (!string.Equals(normalizedResource, current.Resource, StringComparison.Ordinal))
                throw new OAuthProtocolException("invalid_grant", "Requested resource does not match the authorized resource");
        }

        GeneratedOAuthSecret nextSecret = _tokenService.GenerateRefreshToken();
        OAuthRefreshToken next = current.Rotate(nextSecret.Hash, now);

        string accessToken = _tokenService.CreateMcpAccessToken(
            current.UserId,
            current.ClientId,
            current.GetScopes(),
            current.Resource,
            now);

        await _refreshTokens.AddAsync(next, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new OAuthTokenResult
        (
            accessToken,
            "Bearer",
            _settings.AccessTokenLifetimeSeconds,
            nextSecret.PlainValue,
            current.Scopes
        );
    }
}
