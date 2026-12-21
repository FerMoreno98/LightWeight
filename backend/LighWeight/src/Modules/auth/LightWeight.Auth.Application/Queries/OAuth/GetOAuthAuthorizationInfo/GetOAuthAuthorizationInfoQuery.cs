using LightWeight.shared.Mediator;

namespace LightWeight.Auth.Application.Queries.OAuth.GetOAuthAuthorizationInfo;

public sealed record GetOAuthAuthorizationInfoQuery
(
    string ClientId,
    string RedirectUri,
    string ResponseType,
    string CodeChallenge,
    string CodeChallengeMethod,
    string? Scope,
    string? Resource
) : IQuery<OAuthAuthorizationInfoResult>;

public sealed record OAuthAuthorizationInfoResult
(
    string ClientId,
    string ClientName,
    string RedirectUri,
    string RedirectHost,
    string[] Scopes,
    string Resource,
    string Issuer
);
