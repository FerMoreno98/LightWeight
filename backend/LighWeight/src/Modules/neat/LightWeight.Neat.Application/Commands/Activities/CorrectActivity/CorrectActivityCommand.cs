using LightWeight.shared.Mediator;

namespace LightWeight.Neat.Application.Commands.Activities.CorrectActivity;

/// <summary>Corrects a logged activity from the history, e.g. to move it to the day it was forgotten</summary>
public sealed record CorrectActivityCommand(Guid ActivityLogId, Guid UserId, DateOnly Date, int Times, int CaloriesPerTime) : ICommand;
