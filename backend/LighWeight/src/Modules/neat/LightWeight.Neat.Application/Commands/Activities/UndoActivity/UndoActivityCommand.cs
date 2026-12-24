using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Activities.UndoActivity;

/// <summary>Takes back one time of an activity today; the last one deletes the log. Returns the times of today</summary>
public sealed record UndoActivityCommand(Guid TemplateId, Guid UserId) : ICommand<int>;
