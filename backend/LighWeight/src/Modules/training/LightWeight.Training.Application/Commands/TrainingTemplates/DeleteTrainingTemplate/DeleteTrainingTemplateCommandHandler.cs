using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.DeleteTrainingTemplate;

public sealed class DeleteTrainingTemplateCommandHandler : ICommandHandler<DeleteTrainingTemplateCommand>
{
    private readonly ITrainingUnitOfWork _UOW;
    private readonly IProgramRepository _programRepository;
    private readonly IMacrocycleRepository _macrocycleRepository;

    public DeleteTrainingTemplateCommandHandler(ITrainingUnitOfWork uOW, IProgramRepository programRepository, IMacrocycleRepository macrocycleRepository)
    {
        _UOW = uOW;
        _programRepository = programRepository;
        _macrocycleRepository = macrocycleRepository;
    }

    public async Task HandleAsync(DeleteTrainingTemplateCommand command, CancellationToken ct = default)
    {
        Program? program = await _programRepository.GetByTrainingTemplateIdAsync(command.TrainingTemplateId)
        ?? throw new TrainingTemplateNotFoundApplicationException();
        if(command.UserId != program.UserId)
        {
            throw new UnauthorizedAccessException();
        }
        if(!command.AllowCurrentWeek && await IsTemplateOfCurrentWeekAsync(command))
        {
            throw new TemplateOfCurrentWeekApplicationException();
        }
        program.DeleteTrainingTemplate(command.TrainingTemplateId, DateTime.UtcNow);
        await _UOW.SaveChangesAsync(ct);
    }

    private async Task<bool> IsTemplateOfCurrentWeekAsync(DeleteTrainingTemplateCommand command)
    {
        Macrocycle? macrocycle = await _macrocycleRepository.GetActiveOfAUserAsync(command.UserId);
        return macrocycle?.ActiveMesocycle?.ActiveMicrocycle?.TrainingTemplateId == command.TrainingTemplateId;
    }
}
