using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.DeleteTrainingTemplate;

/// <param name="AllowCurrentWeek">
/// False rejects the template of the week in progress, whose remaining sessions could not be started. The app asks the
/// user before calling; a caller that can't be sure the user knows sends false first
/// </param>
public sealed record DeleteTrainingTemplateCommand(Guid TrainingTemplateId, Guid UserId, bool AllowCurrentWeek = true) : ICommand;