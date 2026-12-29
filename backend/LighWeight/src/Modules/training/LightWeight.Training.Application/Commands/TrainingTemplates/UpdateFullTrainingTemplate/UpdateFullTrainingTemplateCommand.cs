using LightWeight.shared.Mediator;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.UpdateFullTrainingTemplate;

/// <summary>Applies several changes to a template of the user in one go: all of them or none</summary>
public sealed record UpdateFullTrainingTemplateCommand(Guid TrainingTemplateId, Guid UserId, TemplateChanges Changes) : ICommand;
