using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Services;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.PersonalAccessTokens.CreatePersonalAccessToken;

public sealed class CreatePersonalAccessTokenCommandHandler
    : ICommandHandler<CreatePersonalAccessTokenCommand, CreatePersonalAccessTokenResult>
{
    private readonly IPersonalAccessTokenRepository _repository;
    private readonly IPersonalAccessTokenGenerator _generator;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public CreatePersonalAccessTokenCommandHandler
    (
        IPersonalAccessTokenRepository repository,
        IPersonalAccessTokenGenerator generator,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _repository = repository;
        _generator = generator;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task<CreatePersonalAccessTokenResult> HandleAsync
    (
        CreatePersonalAccessTokenCommand command,
        CancellationToken cancellationToken = default
    )
    {
        DateTime now = _clock.UtcNow;
        int activeCount = await _repository.CountActiveByUserIdAsync(command.UserId, now, cancellationToken);
        GeneratedPersonalAccessToken generated = _generator.Generate();

        DateTime? expiresAtUtc = command.ExpiresAt is { } expiry
            ? (expiry.Kind == DateTimeKind.Local ? expiry.ToUniversalTime() : DateTime.SpecifyKind(expiry, DateTimeKind.Utc))
            : null;

        PersonalAccessToken token = PersonalAccessToken.Create
        (
            command.UserId,
            command.Name,
            generated.TokenPrefix,
            generated.TokenHash,
            command.AllowTrainingWrite ? [McpScopes.Read, McpScopes.TrainingWrite] : [McpScopes.Read],
            now,
            expiresAtUtc,
            activeCount
        );

        await _repository.AddAsync(token, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return new CreatePersonalAccessTokenResult
        (
            token.Id,
            token.Name,
            token.TokenPrefix,
            generated.PlainToken,
            token.GetScopes(),
            token.CreatedAt,
            token.ExpiresAt
        );
    }
}
