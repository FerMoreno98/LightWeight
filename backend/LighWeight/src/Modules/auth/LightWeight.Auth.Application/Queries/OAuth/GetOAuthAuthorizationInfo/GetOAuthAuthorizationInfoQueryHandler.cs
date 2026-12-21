using LightWeight.Auth.Application.Commands.OAuth;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Queries.OAuth.GetOAuthAuthorizationInfo;

public sealed class GetOAuthAuthorizationInfoQueryHandler
    : IQueryHandler<GetOAuthAuthorizationInfoQuery, OAuthAuthorizationInfoResult>
{
    private readonly IOAuthClientRepository _clients;
    private readonly IOAuthSettings _settings;

    public GetOAuthAuthorizationInfoQueryHandler(IOAuthClientRepository clients, IOAuthSettings settings)
    {
        _clients = clients;
        _settings = settings;
    }

    public async Task<OAuthAuthorizationInfoResult> HandleAsync
    (
        GetOAuthAuthorizationInfoQuery query,
        CancellationToken ct = default
    )
    {
        OAuthClient client = await _clients.GetByClientIdAsync(query.ClientId, ct)
            ?? throw new OAuthProtocolException("invalid_client", "Unknown OAuth client");

        if (!client.IsRedirectUriRegistered(query.RedirectUri))
            throw new OAuthProtocolException("invalid_redirect_uri", "The redirect_uri is not registered for this client");

        OAuthRequestRules.ValidateAuthorizationParameters(query.ResponseType, query.CodeChallenge, query.CodeChallengeMethod);
        string[] scopes = OAuthRequestRules.ParseAndValidateScopes(query.Scope);
        string resource = OAuthRequestRules.ValidateAndNormalizeResource(query.Resource, _settings.McpResourceUri);

        string redirectHost = new Uri(query.RedirectUri, UriKind.Absolute).Host;

        return new OAuthAuthorizationInfoResult
        (
            client.ClientId,
            client.ClientName,
            query.RedirectUri,
            redirectHost,
            scopes,
            resource,
            _settings.Issuer
        );
    }
}
