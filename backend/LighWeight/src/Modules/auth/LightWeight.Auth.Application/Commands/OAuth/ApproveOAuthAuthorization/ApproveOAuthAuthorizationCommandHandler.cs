using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Exceptions;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.OAuth.ApproveOAuthAuthorization;

public sealed class ApproveOAuthAuthorizationCommandHandler
    : ICommandHandler<ApproveOAuthAuthorizationCommand, ApproveOAuthAuthorizationResult>
{
    private readonly IOAuthClientRepository _clients;
    private readonly IOAuthAuthorizationCodeRepository _codes;
    private readonly IOAuthTokenService _tokenService;
    private readonly IOAuthSettings _settings;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public ApproveOAuthAuthorizationCommandHandler
    (
        IOAuthClientRepository clients,
        IOAuthAuthorizationCodeRepository codes,
        IOAuthTokenService tokenService,
        IOAuthSettings settings,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _clients = clients;
        _codes = codes;
        _tokenService = tokenService;
        _settings = settings;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<ApproveOAuthAuthorizationResult> HandleAsync
    (
        ApproveOAuthAuthorizationCommand command,
        CancellationToken cancellationToken = default
    )
    {
        if (command.UserId == Guid.Empty)
            throw new OAuthProtocolException("invalid_request", "Authenticated user is required");

        OAuthClient client = await _clients.GetByClientIdAsync(command.ClientId, cancellationToken)
            ?? throw new OAuthProtocolException("invalid_client", "Unknown OAuth client");

        if (!client.IsRedirectUriRegistered(command.RedirectUri))
            throw new OAuthProtocolException("invalid_redirect_uri", "The redirect_uri is not registered for this client");

        OAuthRequestRules.ValidateAuthorizationParameters(command.ResponseType, command.CodeChallenge, command.CodeChallengeMethod);
        string[] scopes = OAuthRequestRules.ParseAndValidateScopes(command.Scope);
        string resource = OAuthRequestRules.ValidateAndNormalizeResource(command.Resource, _settings.McpResourceUri);

        GeneratedOAuthSecret generated = _tokenService.GenerateAuthorizationCode();
        OAuthAuthorizationCode code = OAuthAuthorizationCode.Issue
        (
            generated.Hash,
            client.ClientId,
            command.UserId,
            command.RedirectUri,
            command.CodeChallenge,
            resource,
            scopes,
            _clock.UtcNow
        );

        await _codes.AddAsync(code, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        string redirectUrl = OAuthRequestRules.BuildCallbackUrl(
            command.RedirectUri,
            [
                ("code", generated.PlainValue),
                ("state", command.State),
                ("iss", _settings.Issuer)
            ]);

        return new ApproveOAuthAuthorizationResult(redirectUrl);
    }
}
