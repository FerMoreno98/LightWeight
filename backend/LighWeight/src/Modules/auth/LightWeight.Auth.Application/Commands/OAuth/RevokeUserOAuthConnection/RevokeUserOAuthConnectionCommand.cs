using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.OAuth.RevokeUserOAuthConnection;

/// <summary>Disconnects an OAuth app (revoking its entire refresh token family) from the user's Profile</summary>
public sealed record RevokeUserOAuthConnectionCommand(Guid UserId, Guid FamilyId) : ICommand;
