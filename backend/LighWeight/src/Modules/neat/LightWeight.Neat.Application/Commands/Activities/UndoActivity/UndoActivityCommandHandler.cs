using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Neat.Application.Commands.Activities.UndoActivity;

public sealed class UndoActivityCommandHandler : ICommandHandler<UndoActivityCommand, int>
{
    private readonly IActivityLogRepository _logs;
    private readonly INeatUnitOfWork _uow;
    private readonly IClock _clock;

    public UndoActivityCommandHandler(IActivityLogRepository logs, INeatUnitOfWork uow, IClock clock)
    {
        _logs = logs;
        _uow = uow;
        _clock = clock;
    }

    public async Task<int> HandleAsync(UndoActivityCommand command, CancellationToken ct = default)
    {
        ActivityLog log = await _logs.GetOfATemplateAsync(command.TemplateId, UserCalendar.Today(_clock.UtcNow), ct)
            ?? throw new ActivityNotFoundApplicationException();
        if (log.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        bool empty = log.RemoveOne();
        if (empty)
            _logs.Remove(log);
        await _uow.SaveChangesAsync(ct);
        return empty ? 0 : log.Times;
    }
}
