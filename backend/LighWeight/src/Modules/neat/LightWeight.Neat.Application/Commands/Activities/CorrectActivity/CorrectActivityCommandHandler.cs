using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Neat.Application.Commands.Activities.CorrectActivity;

public sealed class CorrectActivityCommandHandler : ICommandHandler<CorrectActivityCommand>
{
    private readonly IActivityLogRepository _logs;
    private readonly INeatUnitOfWork _uow;
    private readonly IClock _clock;

    public CorrectActivityCommandHandler(IActivityLogRepository logs, INeatUnitOfWork uow, IClock clock)
    {
        _logs = logs;
        _uow = uow;
        _clock = clock;
    }

    public async Task HandleAsync(CorrectActivityCommand command, CancellationToken ct = default)
    {
        ActivityLog log = await _logs.GetByIdAsync(command.ActivityLogId, ct)
            ?? throw new ActivityNotFoundApplicationException();
        if (log.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        // One log per activity and day: moving it onto another one is not merged, the user decides which one to keep
        if (command.Date != log.Date && await _logs.GetOfATemplateAsync(log.TemplateId, command.Date, ct) is not null)
            throw new ActivityAlreadyLoggedApplicationException();

        log.Correct(command.Date, command.Times, command.CaloriesPerTime, UserCalendar.Today(_clock.UtcNow));
        await _uow.SaveChangesAsync(ct);
    }
}
