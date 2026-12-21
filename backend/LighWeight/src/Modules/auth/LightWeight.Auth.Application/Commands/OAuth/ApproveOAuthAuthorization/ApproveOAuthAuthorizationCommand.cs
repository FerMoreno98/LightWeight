using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.OAuth.ApproveOAuthAuthorization;

public sealed record ApproveOAuthAuthorizationCommand
(
    Guid UserId,
    string ClientId,
    string RedirectUri,
    string ResponseType,
    string CodeChallenge,
    string CodeChallengeMethod,
    string? Scope,
    string? State,
    string? Resource
) : ICommand<ApproveOAuthAuthorizationResult>;

public sealed record ApproveOAuthAuthorizationResult(string RedirectUrl);
