using LightWeight.shared.Mediator;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.CreateFullTrainingTemplate;

/// <summary>
/// Creates a template with all its sessions, sets and supersets at the end of a program of the user, in a single save:
/// either everything is stored or nothing is. Returns the id of the template
/// </summary>
public sealed record CreateFullTrainingTemplateCommand
(
    Guid ProgramId,
    Guid UserId,
    TemplatePlan Plan
) : ICommand<Guid>;
