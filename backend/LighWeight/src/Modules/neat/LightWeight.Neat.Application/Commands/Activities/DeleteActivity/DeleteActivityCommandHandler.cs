using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Activities.DeleteActivity;

public sealed class DeleteActivityCommandHandler : ICommandHandler<DeleteActivityCommand>
{
    private readonly IActivityLogRepository _logs;
    private readonly INeatUnitOfWork _uow;

    public DeleteActivityCommandHandler(IActivityLogRepository logs, INeatUnitOfWork uow)
    {
        _logs = logs;
        _uow = uow;
    }

    public async Task HandleAsync(DeleteActivityCommand command, CancellationToken ct = default)
    {
        ActivityLog log = await _logs.GetByIdAsync(command.ActivityLogId, ct)
            ?? throw new ActivityNotFoundApplicationException();
        if (log.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        log.Delete();
        _logs.Remove(log);
        await _uow.SaveChangesAsync(ct);
    }
}
