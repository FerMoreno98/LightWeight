using LightWeight.shared.Mediator;
using LightWeight.Training.Application.TemplatePlans;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Uow;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.CreateFullTrainingTemplate;

public sealed class CreateFullTrainingTemplateCommandHandler : ICommandHandler<CreateFullTrainingTemplateCommand, Guid>
{
    private readonly TemplatePlanBuilder _planBuilder;
    private readonly ITrainingUnitOfWork _UOW;

    public CreateFullTrainingTemplateCommandHandler(TemplatePlanBuilder planBuilder, ITrainingUnitOfWork uOW)
    {
        _planBuilder = planBuilder;
        _UOW = uOW;
    }

    public async Task<Guid> HandleAsync(CreateFullTrainingTemplateCommand command, CancellationToken ct = default)
    {
        Program program = await _planBuilder.GetProgramAsync(command.ProgramId, command.UserId);
        TrainingTemplate template = await _planBuilder.BuildAsync(command.Plan);
        program.AddTrainingTemplate(template);
        await _UOW.SaveChangesAsync(ct);
        return template.Id;
    }
}
