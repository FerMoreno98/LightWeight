using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.OAuth.ExchangeOAuthCode;

public sealed record ExchangeOAuthCodeCommand
(
    string Code,
    string ClientId,
    string RedirectUri,
    string CodeVerifier,
    string? Resource = null
) : ICommand<OAuthTokenResult>;

public sealed record OAuthTokenResult
(
    string AccessToken,
    string TokenType,
    int ExpiresIn,
    string RefreshToken,
    string Scope
);
