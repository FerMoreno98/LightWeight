using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Application.TemplatePlans;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.UpdateFullTrainingTemplate;

public sealed class UpdateFullTrainingTemplateCommandHandler : ICommandHandler<UpdateFullTrainingTemplateCommand>
{
    private readonly IProgramRepository _programRepository;
    private readonly TemplateChangesApplier _changesApplier;
    private readonly ITrainingUnitOfWork _UOW;

    public UpdateFullTrainingTemplateCommandHandler(IProgramRepository programRepository, TemplateChangesApplier changesApplier, ITrainingUnitOfWork uOW)
    {
        _programRepository = programRepository;
        _changesApplier = changesApplier;
        _UOW = uOW;
    }

    public async Task HandleAsync(UpdateFullTrainingTemplateCommand command, CancellationToken ct = default)
    {
        Program? program = await _programRepository.GetByTrainingTemplateIdAsync(command.TrainingTemplateId);
        // A template of another user gives the same error as one that does not exist
        if(program is null || program.UserId != command.UserId)
        {
            throw new TrainingTemplateNotFoundApplicationException();
        }
        TrainingTemplate template = program.trainingTemplates.SingleOrDefault(t => t.Id == command.TrainingTemplateId)
            ?? throw new TrainingTemplateNotFoundApplicationException();
        await _changesApplier.ApplyAsync(template, command.Changes, DateTime.UtcNow);
        await _UOW.SaveChangesAsync(ct);
    }
}
