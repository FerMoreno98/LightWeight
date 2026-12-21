using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.OAuth.RevokeOAuthToken;

/// <summary>RFC 7009 token revocation endpoint command (silent no-op on unknown tokens)</summary>
public sealed record RevokeOAuthTokenCommand(string Token, string? ClientId = null) : ICommand;
