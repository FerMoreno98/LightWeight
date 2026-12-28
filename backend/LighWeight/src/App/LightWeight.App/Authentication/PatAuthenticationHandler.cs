using System.Security.Claims;
using System.Text.Encodings.Web;
using LightWeight.Auth.Application.Queries.PersonalAccessTokens.ValidatePersonalAccessToken;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Services;
using LightWeight.shared.Mediator;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace LightWeight.App.Authentication;

/// <summary>
/// Authenticates external clients (such as MCP) using <c>Authorization: Bearer lw_pat_...</c>.
/// Isolated from <c>JwtBearer</c> so PATs cannot access standard web endpoints and web JWTs are
/// not accepted by PAT-only authorization policies.
/// </summary>
public sealed class PatAuthenticationHandler : AuthenticationHandler<AuthenticationSchemeOptions>
{
    public const string SchemeName = "Pat";
    public const string McpOAuthScheme = "McpOAuth";
    public const string McpReadPolicy = "McpRead";
    private const string BearerPrefix = "Bearer ";

    private readonly IMediator _mediator;
    private readonly IOAuthSettings _oauthSettings;

    public PatAuthenticationHandler
    (
        IOptionsMonitor<AuthenticationSchemeOptions> options,
        ILoggerFactory logger,
        UrlEncoder encoder,
        IMediator mediator,
        IOAuthSettings oauthSettings
    ) : base(options, logger, encoder)
    {
        _mediator = mediator;
        _oauthSettings = oauthSettings;
    }

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        string? header = Request.Headers.Authorization.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(header)
            || !header.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return AuthenticateResult.NoResult();
        }

        string plainToken = header[BearerPrefix.Length..].Trim();
        if (!plainToken.StartsWith(PersonalAccessToken.TokenPrefixMarker, StringComparison.Ordinal))
            return AuthenticateResult.NoResult();

        if (!PersonalAccessToken.HasValidPlainFormat(plainToken))
            return AuthenticateResult.Fail("Invalid personal access token format");

        ValidatedPersonalAccessTokenResult? validated = await _mediator
            .QueryAsync<ValidatePersonalAccessTokenQuery, ValidatedPersonalAccessTokenResult?>(
                new ValidatePersonalAccessTokenQuery(plainToken),
                Context.RequestAborted);

        if (validated is null)
            return AuthenticateResult.Fail("Invalid or expired personal access token");

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, validated.UserId.ToString())
        };
        foreach (string scope in validated.Scopes)
            claims.Add(new Claim("scope", scope));

        var identity = new ClaimsIdentity(claims, Scheme.Name);
        var principal = new ClaimsPrincipal(identity);
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Scheme.Name));
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.Headers.WWWAuthenticate = BuildMcpWwwAuthenticateHeader(_oauthSettings);
        return base.HandleChallengeAsync(properties);
    }

    /// <summary>
    /// Advertises every scope and not only the required one: clients ask for exactly these, so the user could never
    /// grant writing otherwise. What is granted is decided by the user in the consent screen
    /// </summary>
    public static string BuildMcpWwwAuthenticateHeader(IOAuthSettings settings)
        => $"Bearer realm=\"LightWeight MCP\", resource_metadata=\"{settings.Issuer}/.well-known/oauth-protected-resource/api/mcp\", scope=\"{string.Join(' ', McpScopes.All)}\"";
}
