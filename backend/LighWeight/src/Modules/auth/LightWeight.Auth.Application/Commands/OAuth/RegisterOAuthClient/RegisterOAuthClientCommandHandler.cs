using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.OAuth.RegisterOAuthClient;

public sealed class RegisterOAuthClientCommandHandler
    : ICommandHandler<RegisterOAuthClientCommand, RegisterOAuthClientResult>
{
    private static readonly HashSet<string> SupportedGrantTypes = new(StringComparer.Ordinal)
    {
        "authorization_code",
        "refresh_token"
    };

    private readonly IOAuthClientRepository _clients;
    private readonly IOAuthTokenService _tokenService;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RegisterOAuthClientCommandHandler
    (
        IOAuthClientRepository clients,
        IOAuthTokenService tokenService,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _clients = clients;
        _tokenService = tokenService;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<RegisterOAuthClientResult> HandleAsync
    (
        RegisterOAuthClientCommand command,
        CancellationToken cancellationToken = default
    )
    {
        if (!string.IsNullOrWhiteSpace(command.TokenEndpointAuthMethod)
            && !string.Equals(command.TokenEndpointAuthMethod, "none", StringComparison.Ordinal))
        {
            throw new OAuthProtocolException("invalid_client_metadata", "Only public PKCE clients (token_endpoint_auth_method=none) are supported");
        }

        if (command.GrantTypes is { Count: > 0 } && command.GrantTypes.Any(g => !SupportedGrantTypes.Contains(g)))
            throw new OAuthProtocolException("invalid_client_metadata", "Unsupported grant_type requested");

        if (command.ResponseTypes is { Count: > 0 } && command.ResponseTypes.Any(r => !string.Equals(r, "code", StringComparison.Ordinal)))
            throw new OAuthProtocolException("invalid_client_metadata", "Only response_type=code is supported");

        string resolvedName = ResolveClientName(command.ClientName, command.RedirectUris);
        string clientId = _tokenService.GenerateClientId();
        DateTime now = _clock.UtcNow;

        OAuthClient client = OAuthClient.Register(clientId, resolvedName, command.RedirectUris, now);

        await _clients.AddAsync(client, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new RegisterOAuthClientResult
        (
            client.ClientId,
            client.ClientName,
            client.RedirectUris,
            ["authorization_code", "refresh_token"],
            ["code"],
            "none",
            new DateTimeOffset(DateTime.SpecifyKind(now, DateTimeKind.Utc)).ToUnixTimeSeconds()
        );
    }

    private static string ResolveClientName(string? rawName, IReadOnlyCollection<string>? redirectUris)
    {
        if (!string.IsNullOrWhiteSpace(rawName))
            return rawName.Trim();

        string? first = redirectUris?.FirstOrDefault();
        if (first is not null && Uri.TryCreate(first.Trim(), UriKind.Absolute, out Uri? uri) && !string.IsNullOrWhiteSpace(uri.Host))
            return uri.Host;

        return "MCP Client";
    }
}
