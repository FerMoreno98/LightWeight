using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Commands.OAuth.RegisterOAuthClient;

public sealed record RegisterOAuthClientCommand
(
    string? ClientName,
    IReadOnlyCollection<string> RedirectUris,
    IReadOnlyCollection<string>? GrantTypes = null,
    IReadOnlyCollection<string>? ResponseTypes = null,
    string? TokenEndpointAuthMethod = null
) : ICommand<RegisterOAuthClientResult>;

public sealed record RegisterOAuthClientResult
(
    string ClientId,
    string ClientName,
    IReadOnlyList<string> RedirectUris,
    string[] GrantTypes,
    string[] ResponseTypes,
    string TokenEndpointAuthMethod,
    long ClientIdIssuedAt
);
