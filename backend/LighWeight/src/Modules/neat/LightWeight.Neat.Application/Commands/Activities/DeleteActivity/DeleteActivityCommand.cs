using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Activities.DeleteActivity;

/// <summary>Deletes a logged activity</summary>
public sealed record DeleteActivityCommand(Guid ActivityLogId, Guid UserId) : ICommand;
