using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Neat.Application.Commands.Activities.LogActivity;

public sealed class LogActivityCommandHandler : ICommandHandler<LogActivityCommand, int>
{
    private readonly IActivityTemplateRepository _templates;
    private readonly IActivityLogRepository _logs;
    private readonly INeatUnitOfWork _uow;
    private readonly IClock _clock;

    public LogActivityCommandHandler(IActivityTemplateRepository templates, IActivityLogRepository logs, INeatUnitOfWork uow, IClock clock)
    {
        _templates = templates;
        _logs = logs;
        _uow = uow;
        _clock = clock;
    }

    public async Task<int> HandleAsync(LogActivityCommand command, CancellationToken ct = default)
    {
        ActivityTemplate template = await _templates.GetByIdAsync(command.TemplateId, ct)
            ?? throw new ActivityTemplateNotFoundApplicationException();
        if (template.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        DateOnly today = UserCalendar.Today(_clock.UtcNow);
        ActivityLog? log = await _logs.GetOfATemplateAsync(template.Id, today, ct);
        if (log is null)
        {
            log = ActivityLog.Start(template, today);
            await _logs.AddAsync(log, ct);
        }
        else
        {
            log.AddOne();
        }
        await _uow.SaveChangesAsync(ct);
        return log.Times;
    }
}
