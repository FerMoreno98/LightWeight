using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Commands.TrainingSessions.ChangeTrainingSessionLocation;

/// <summary>Changes or clears the location of a training session while it is still in progress</summary>
public sealed record ChangeTrainingSessionLocationCommand(Guid TrainingSessionId, Guid UserId, Guid? LocationId) : ICommand;
