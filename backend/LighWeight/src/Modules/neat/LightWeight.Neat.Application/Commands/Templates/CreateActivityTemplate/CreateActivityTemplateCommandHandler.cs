using LightWeight.Neat.Application.Exceptions;
using LightWeight.Neat.Domain.Aggregates;
using LightWeight.Neat.Domain.Repositories;
using LightWeight.Neat.Domain.Uow;
using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Templates.CreateActivityTemplate;

public sealed class CreateActivityTemplateCommandHandler : ICommandHandler<CreateActivityTemplateCommand, Guid>
{
    private readonly IActivityTemplateRepository _templates;
    private readonly INeatUnitOfWork _uow;

    public CreateActivityTemplateCommandHandler(IActivityTemplateRepository templates, INeatUnitOfWork uow)
    {
        _templates = templates;
        _uow = uow;
    }

    public async Task<Guid> HandleAsync(CreateActivityTemplateCommand command, CancellationToken ct = default)
    {
        string name = command.Name.Trim();
        if (await _templates.ExistsActiveByNameAsync(command.UserId, name, null, ct))
            throw new ActivityTemplateAlreadyExistsApplicationException();

        ActivityTemplate template = ActivityTemplate.Create(command.UserId, name, command.CaloriesPerTime, command.MinutesPerTime, command.Description);
        await _templates.AddAsync(template, ct);
        await _uow.SaveChangesAsync(ct);
        return template.Id;
    }
}
