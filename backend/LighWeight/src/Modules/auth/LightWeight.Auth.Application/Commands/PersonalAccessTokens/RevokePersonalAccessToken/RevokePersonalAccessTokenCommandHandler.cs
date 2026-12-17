using LightWeight.Auth.Application.Exceptions;
using LightWeight.Auth.Domain.Aggregates;
using LightWeight.Auth.Domain.Repository;
using LightWeight.Auth.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Auth.Application.Commands.PersonalAccessTokens.RevokePersonalAccessToken;

public sealed class RevokePersonalAccessTokenCommandHandler : ICommandHandler<RevokePersonalAccessTokenCommand>
{
    private readonly IPersonalAccessTokenRepository _repository;
    private readonly IAuthUnitOfWork _unitOfWork;
    private readonly IClock _clock;

    public RevokePersonalAccessTokenCommandHandler
    (
        IPersonalAccessTokenRepository repository,
        IAuthUnitOfWork unitOfWork,
        IClock clock
    )
    {
        _repository = repository;
        _unitOfWork = unitOfWork;
        _clock = clock;
    }

    public async Task HandleAsync(RevokePersonalAccessTokenCommand command, CancellationToken cancellationToken = default)
    {
        PersonalAccessToken token = await _repository.GetByIdAsync(command.TokenId, command.UserId, cancellationToken)
            ?? throw new PersonalAccessTokenNotFoundException();

        token.Revoke(_clock.UtcNow);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }
}
