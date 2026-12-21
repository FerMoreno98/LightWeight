using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.OAuth.ExchangeOAuthCode;

public sealed class ExchangeOAuthCodeCommandHandler
    : ICommandHandler<ExchangeOAuthCodeCommand, OAuthTokenResult>
{
    private readonly IOAuthAuthorizationCodeRepository _codes;
    private readonly IOAuthClientRepository _clients;
    private readonly IOAuthRefreshTokenRepository _refreshTokens;
    private readonly IOAuthTokenService _tokenService;
    private readonly IOAuthSettings _settings;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ExchangeOAuthCodeCommandHandler
    (
        IOAuthAuthorizationCodeRepository codes,
        IOAuthClientRepository clients,
        IOAuthRefreshTokenRepository refreshTokens,
        IOAuthTokenService tokenService,
        IOAuthSettings settings,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _codes = codes;
        _clients = clients;
        _refreshTokens = refreshTokens;
        _tokenService = tokenService;
        _settings = settings;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<OAuthTokenResult> HandleAsync
    (
        ExchangeOAuthCodeCommand command,
        CancellationToken cancellationToken = default
    )
    {
        if (!OAuthAuthorizationCode.HasValidPlainCodeFormat(command.Code)
            || !OAuthAuthorizationCode.HasValidCodeVerifierFormat(command.CodeVerifier)
            || string.IsNullOrWhiteSpace(command.ClientId)
            || string.IsNullOrWhiteSpace(command.RedirectUri))
        {
            throw new OAuthProtocolException("invalid_grant", "Authorization code or PKCE parameters are invalid");
        }

        string codeHash = _tokenService.HashSecret(command.Code);
        OAuthAuthorizationCode? code = await _codes.GetByCodeHashAsync(codeHash, cancellationToken);
        if (code is null)
            throw new OAuthProtocolException("invalid_grant", "Invalid or unknown authorization code");

        DateTime now = _clock.UtcNow;

        // OAuth 2.1 §4.1.2: replay of a previously used authorization code revokes all tokens issued from it
        if (code.IsUsed)
        {
            List<OAuthRefreshToken> familyTokens = await _refreshTokens.GetByFamilyIdAsync(code.FamilyId, cancellationToken);
            if (familyTokens.Count > 0)
            {
                foreach (OAuthRefreshToken familyToken in familyTokens)
                    familyToken.Revoke(now);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }
            throw new OAuthProtocolException("invalid_grant", "Authorization code has already been used");
        }

        if (code.IsExpired(now))
            throw new OAuthProtocolException("invalid_grant", "Authorization code has expired");

        if (!string.Equals(code.ClientId, command.ClientId, StringComparison.Ordinal)
            || !string.Equals(code.RedirectUri, command.RedirectUri, StringComparison.Ordinal))
        {
            throw new OAuthProtocolException("invalid_grant", "Client or redirect URI does not match the authorization code");
        }

        if (!string.IsNullOrWhiteSpace(command.Resource))
        {
            string normalizedResource = OAuthRequestRules.ValidateAndNormalizeResource(command.Resource, _settings.McpResourceUri);
            if (!string.Equals(normalizedResource, code.Resource, StringComparison.Ordinal))
                throw new OAuthProtocolException("invalid_grant", "Requested resource does not match the authorized resource");
        }

        if (!_tokenService.VerifyPkceS256(command.CodeVerifier, code.CodeChallenge))
            throw new OAuthProtocolException("invalid_grant", "PKCE code_verifier verification failed");

        OAuthClient client = await _clients.GetByClientIdAsync(code.ClientId, cancellationToken)
            ?? throw new OAuthProtocolException("invalid_client", "OAuth client no longer exists");

        code.MarkUsed(now);

        string[] scopes = code.GetScopes();
        GeneratedOAuthSecret refreshSecret = _tokenService.GenerateRefreshToken();
        OAuthRefreshToken refreshToken = OAuthRefreshToken.CreateInitial
        (
            code.FamilyId,
            refreshSecret.Hash,
            client.ClientId,
            client.ClientName,
            code.UserId,
            scopes,
            code.Resource,
            now
        );

        string accessToken = _tokenService.CreateMcpAccessToken(
            code.UserId,
            client.ClientId,
            scopes,
            code.Resource,
            now);

        await _refreshTokens.AddAsync(refreshToken, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new OAuthTokenResult
        (
            accessToken,
            "Bearer",
            _settings.AccessTokenLifetimeSeconds,
            refreshSecret.PlainValue,
            code.Scopes
        );
    }
}
