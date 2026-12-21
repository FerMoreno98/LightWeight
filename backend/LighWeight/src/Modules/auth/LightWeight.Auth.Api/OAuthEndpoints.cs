using System.Security.Claims;
using System.Text.Json.Serialization;
using LightWeight.Auth.Api.DTOs;
using LightWeight.Auth.Application.Commands.OAuth.ApproveOAuthAuthorization;
using LightWeight.Auth.Application.Commands.OAuth.ExchangeOAuthCode;
using LightWeight.Auth.Application.Commands.OAuth.RefreshOAuthToken;
using LightWeight.Auth.Application.Commands.OAuth.RegisterOAuthClient;
using LightWeight.Auth.Application.Commands.OAuth.RevokeOAuthToken;
using LightWeight.Auth.Application.Commands.OAuth.RevokeUserOAuthConnection;
using LightWeight.Auth.Application.Queries.OAuth.GetOAuthAuthorizationInfo;
using LightWeight.Auth.Application.Queries.OAuth.GetUserOAuthConnections;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Services;
using LightWeight.shared.Mediator;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LightWeight.Auth.Api;

public static class OAuthEndpoints
{
    public const string OAuthRegisterPolicy = "auth-oauth-register";
    public const string OAuthTokenPolicy = "auth-oauth-token";

    public static IEndpointRouteBuilder MapOAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // RFC 9728 Protected Resource Metadata (serve both path-suffixed and root for broad MCP client compatibility)
        app.MapGet("/.well-known/oauth-protected-resource", GetProtectedResourceMetadata);
        app.MapGet("/.well-known/oauth-protected-resource/api/mcp", GetProtectedResourceMetadata);

        // RFC 8414 Authorization Server Metadata
        app.MapGet("/.well-known/oauth-authorization-server", GetAuthorizationServerMetadata);

        var oauth = app.MapGroup("/api/auth/oauth");

        // RFC 7591 Dynamic Client Registration (public, IP rate-limited)
        oauth.MapPost("/register", RegisterClient).RequireRateLimiting(OAuthRegisterPolicy);

        // RFC 6749 / OAuth 2.1 Token & RFC 7009 Revocation (form-urlencoded, IP rate-limited)
        oauth.MapPost("/token", Token).RequireRateLimiting(OAuthTokenPolicy);
        oauth.MapPost("/revoke", Revoke).RequireRateLimiting(OAuthTokenPolicy);

        // Browser consent & Profile connection management (protected by standard web JWT)
        oauth.MapGet("/authorize-info", GetAuthorizationInfo).RequireAuthorization();
        oauth.MapPost("/approve", ApproveAuthorization).RequireAuthorization();
        oauth.MapGet("/connections", GetConnections).RequireAuthorization();
        oauth.MapDelete("/connections/{familyId:guid}", DisconnectApp).RequireAuthorization();

        return app;
    }

    private static IResult GetProtectedResourceMetadata(IOAuthSettings settings)
    {
        var metadata = new ProtectedResourceMetadataResponse
        (
            settings.McpResourceUri,
            [settings.Issuer],
            [PersonalAccessToken.McpReadScope],
            ["header"]
        );
        return TypedResults.Ok(metadata);
    }

    private static IResult GetAuthorizationServerMetadata(IOAuthSettings settings)
    {
        var metadata = new AuthorizationServerMetadataResponse
        (
            settings.Issuer,
            $"{settings.FrontendBaseUrl}/oauth/authorize",
            $"{settings.Issuer}/api/auth/oauth/token",
            $"{settings.Issuer}/api/auth/oauth/register",
            $"{settings.Issuer}/api/auth/oauth/revoke",
            ["code"],
            ["authorization_code", "refresh_token"],
            ["none"],
            [OAuthAuthorizationCode.RequiredCodeChallengeMethod],
            [PersonalAccessToken.McpReadScope],
            true
        );
        return TypedResults.Ok(metadata);
    }

    private static async Task<IResult> RegisterClient(
        OAuthClientRegistrationRequest request,
        IMediator mediator,
        HttpContext httpContext,
        CancellationToken ct)
    {
        SetNoStoreHeaders(httpContext);
        try
        {
            RegisterOAuthClientResult result = await mediator.SendAsync<RegisterOAuthClientCommand, RegisterOAuthClientResult>(
                new RegisterOAuthClientCommand(
                    request.ClientName,
                    request.RedirectUris ?? [],
                    request.GrantTypes,
                    request.ResponseTypes,
                    request.TokenEndpointAuthMethod),
                ct);

            var response = new OAuthClientRegistrationResponse
            (
                result.ClientId,
                result.ClientName,
                result.RedirectUris,
                result.GrantTypes,
                result.ResponseTypes,
                result.TokenEndpointAuthMethod,
                result.ClientIdIssuedAt
            );

            return TypedResults.Created($"/api/auth/oauth/clients/{response.ClientId}", response);
        }
        catch (OAuthProtocolException ex)
        {
            return OAuthBadRequest(ex);
        }
    }

    private static async Task<IResult> Token(
        HttpContext httpContext,
        IMediator mediator,
        CancellationToken ct)
    {
        SetNoStoreHeaders(httpContext);

        if (!httpContext.Request.HasFormContentType)
            return TypedResults.BadRequest(new OAuthErrorResponse("invalid_request", "Content-Type must be application/x-www-form-urlencoded"));

        IFormCollection form = await httpContext.Request.ReadFormAsync(ct);
        string grantType = form["grant_type"].ToString();
        string clientId = form["client_id"].ToString();
        string? resource = NullIfBlank(form["resource"].ToString());

        try
        {
            OAuthTokenResult result = grantType switch
            {
                "authorization_code" => await mediator.SendAsync<ExchangeOAuthCodeCommand, OAuthTokenResult>(
                    new ExchangeOAuthCodeCommand(
                        form["code"].ToString(),
                        clientId,
                        form["redirect_uri"].ToString(),
                        form["code_verifier"].ToString(),
                        resource),
                    ct),

                "refresh_token" => await mediator.SendAsync<RefreshOAuthTokenCommand, OAuthTokenResult>(
                    new RefreshOAuthTokenCommand(
                        form["refresh_token"].ToString(),
                        clientId,
                        resource),
                    ct),

                _ => throw new OAuthProtocolException("unsupported_grant_type", "Only authorization_code and refresh_token grant types are supported")
            };

            return TypedResults.Ok(new OAuthTokenHttpResponse(
                result.AccessToken,
                result.TokenType,
                result.ExpiresIn,
                result.RefreshToken,
                result.Scope));
        }
        catch (OAuthProtocolException ex)
        {
            return OAuthBadRequest(ex);
        }
    }

    private static async Task<IResult> Revoke(
        HttpContext httpContext,
        IMediator mediator,
        CancellationToken ct)
    {
        SetNoStoreHeaders(httpContext);

        if (httpContext.Request.HasFormContentType)
        {
            IFormCollection form = await httpContext.Request.ReadFormAsync(ct);
            string token = form["token"].ToString();
            string? clientId = NullIfBlank(form["client_id"].ToString());
            if (!string.IsNullOrWhiteSpace(token))
                await mediator.SendAsync(new RevokeOAuthTokenCommand(token, clientId), ct);
        }

        // RFC 7009 §2.2: always return 200 OK
        return TypedResults.Ok();
    }

    private static async Task<IResult> GetAuthorizationInfo(
        HttpContext httpContext,
        IMediator mediator,
        CancellationToken ct)
    {
        SetNoStoreHeaders(httpContext);
        IQueryCollection q = httpContext.Request.Query;

        try
        {
            OAuthAuthorizationInfoResult info = await mediator.QueryAsync<GetOAuthAuthorizationInfoQuery, OAuthAuthorizationInfoResult>(
                new GetOAuthAuthorizationInfoQuery(
                    q["client_id"].ToString(),
                    q["redirect_uri"].ToString(),
                    q["response_type"].ToString(),
                    q["code_challenge"].ToString(),
                    q["code_challenge_method"].ToString(),
                    NullIfBlank(q["scope"].ToString()),
                    NullIfBlank(q["resource"].ToString())),
                ct);

            return TypedResults.Ok(info);
        }
        catch (OAuthProtocolException ex)
        {
            return OAuthBadRequest(ex);
        }
    }

    private static async Task<IResult> ApproveAuthorization(
        ApproveOAuthAuthorizationRequest request,
        HttpContext httpContext,
        IMediator mediator,
        CancellationToken ct)
    {
        SetNoStoreHeaders(httpContext);
        Guid userId = GetAuthenticatedUserId(httpContext);

        try
        {
            ApproveOAuthAuthorizationResult result = await mediator.SendAsync<ApproveOAuthAuthorizationCommand, ApproveOAuthAuthorizationResult>(
                new ApproveOAuthAuthorizationCommand(
                    userId,
                    request.ClientId,
                    request.RedirectUri,
                    request.ResponseType,
                    request.CodeChallenge,
                    request.CodeChallengeMethod,
                    request.Scope,
                    request.State,
                    request.Resource),
                ct);

            return TypedResults.Ok(result);
        }
        catch (OAuthProtocolException ex)
        {
            return OAuthBadRequest(ex);
        }
    }

    private static async Task<IResult> GetConnections(
        HttpContext httpContext,
        IMediator mediator,
        CancellationToken ct)
    {
        SetNoStoreHeaders(httpContext);
        Guid userId = GetAuthenticatedUserId(httpContext);
        List<UserOAuthConnectionSummary> connections = await mediator.QueryAsync<GetUserOAuthConnectionsQuery, List<UserOAuthConnectionSummary>>(
            new GetUserOAuthConnectionsQuery(userId), ct);
        return TypedResults.Ok(connections);
    }

    private static async Task<IResult> DisconnectApp(
        Guid familyId,
        HttpContext httpContext,
        IMediator mediator,
        CancellationToken ct)
    {
        Guid userId = GetAuthenticatedUserId(httpContext);
        await mediator.SendAsync(new RevokeUserOAuthConnectionCommand(userId, familyId), ct);
        return TypedResults.NoContent();
    }

    private static IResult OAuthBadRequest(OAuthProtocolException ex)
        => TypedResults.BadRequest(new OAuthErrorResponse(ex.ErrorCode, ex.Message));

    private static void SetNoStoreHeaders(HttpContext httpContext)
    {
        httpContext.Response.Headers.CacheControl = "no-store";
        httpContext.Response.Headers.Pragma = "no-cache";
    }

    private static string? NullIfBlank(string value)
        => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private static Guid GetAuthenticatedUserId(HttpContext httpContext)
    {
        string? rawId = httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!Guid.TryParse(rawId, out Guid userId))
            throw new UnauthorizedAccessException();
        return userId;
    }

    private sealed record ProtectedResourceMetadataResponse
    (
        [property: JsonPropertyName("resource")] string Resource,
        [property: JsonPropertyName("authorization_servers")] string[] AuthorizationServers,
        [property: JsonPropertyName("scopes_supported")] string[] ScopesSupported,
        [property: JsonPropertyName("bearer_methods_supported")] string[] BearerMethodsSupported
    );

    private sealed record AuthorizationServerMetadataResponse
    (
        [property: JsonPropertyName("issuer")] string Issuer,
        [property: JsonPropertyName("authorization_endpoint")] string AuthorizationEndpoint,
        [property: JsonPropertyName("token_endpoint")] string TokenEndpoint,
        [property: JsonPropertyName("registration_endpoint")] string RegistrationEndpoint,
        [property: JsonPropertyName("revocation_endpoint")] string RevocationEndpoint,
        [property: JsonPropertyName("response_types_supported")] string[] ResponseTypesSupported,
        [property: JsonPropertyName("grant_types_supported")] string[] GrantTypesSupported,
        [property: JsonPropertyName("token_endpoint_auth_methods_supported")] string[] TokenEndpointAuthMethodsSupported,
        [property: JsonPropertyName("code_challenge_methods_supported")] string[] CodeChallengeMethodsSupported,
        [property: JsonPropertyName("scopes_supported")] string[] ScopesSupported,
        [property: JsonPropertyName("authorization_response_iss_parameter_supported")] bool AuthorizationResponseIssParameterSupported
    );
}
