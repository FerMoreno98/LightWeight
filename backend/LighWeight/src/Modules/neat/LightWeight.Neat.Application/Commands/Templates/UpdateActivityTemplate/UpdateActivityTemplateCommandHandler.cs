using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Templates.UpdateActivityTemplate;

public sealed class UpdateActivityTemplateCommandHandler : ICommandHandler<UpdateActivityTemplateCommand>
{
    private readonly IActivityTemplateRepository _templates;
    private readonly INeatUnitOfWork _uow;

    public UpdateActivityTemplateCommandHandler(IActivityTemplateRepository templates, INeatUnitOfWork uow)
    {
        _templates = templates;
        _uow = uow;
    }

    public async Task HandleAsync(UpdateActivityTemplateCommand command, CancellationToken ct = default)
    {
        ActivityTemplate template = await _templates.GetByIdAsync(command.TemplateId, ct)
            ?? throw new ActivityTemplateNotFoundApplicationException();
        if (template.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        string name = command.Name.Trim();
        if (await _templates.ExistsActiveByNameAsync(command.UserId, name, template.Id, ct))
            throw new ActivityTemplateAlreadyExistsApplicationException();

        template.Update(name, command.CaloriesPerTime, command.MinutesPerTime, command.Description);
        await _uow.SaveChangesAsync(ct);
    }
}
