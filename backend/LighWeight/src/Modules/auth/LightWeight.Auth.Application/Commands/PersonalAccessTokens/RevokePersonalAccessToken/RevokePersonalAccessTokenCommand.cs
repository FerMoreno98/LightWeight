using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.PersonalAccessTokens.RevokePersonalAccessToken;

public sealed record RevokePersonalAccessTokenCommand(Guid UserId, Guid TokenId) : ICommand;
