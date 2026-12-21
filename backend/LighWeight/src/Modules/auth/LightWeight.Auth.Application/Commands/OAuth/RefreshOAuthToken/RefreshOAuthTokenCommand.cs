using LightWeight.Auth.Application.Commands.OAuth.ExchangeOAuthCode;
using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.OAuth.RefreshOAuthToken;

public sealed record RefreshOAuthTokenCommand
(
    string RefreshToken,
    string ClientId,
    string? Resource = null
) : ICommand<OAuthTokenResult>;
