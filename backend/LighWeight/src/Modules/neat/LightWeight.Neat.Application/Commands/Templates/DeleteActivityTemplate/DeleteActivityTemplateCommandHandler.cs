using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Mediator;
using LightWeight.shared.Types;

namespace LightWeight.Neat.Application.Commands.Templates.DeleteActivityTemplate;

public sealed class DeleteActivityTemplateCommandHandler : ICommandHandler<DeleteActivityTemplateCommand>
{
    private readonly IActivityTemplateRepository _templates;
    private readonly INeatUnitOfWork _uow;
    private readonly IClock _clock;

    public DeleteActivityTemplateCommandHandler(IActivityTemplateRepository templates, INeatUnitOfWork uow, IClock clock)
    {
        _templates = templates;
        _uow = uow;
        _clock = clock;
    }

    public async Task HandleAsync(DeleteActivityTemplateCommand command, CancellationToken ct = default)
    {
        ActivityTemplate template = await _templates.GetByIdAsync(command.TemplateId, ct)
            ?? throw new ActivityTemplateNotFoundApplicationException();
        if (template.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        template.Delete(_clock.UtcNow);
        await _uow.SaveChangesAsync(ct);
    }
}
