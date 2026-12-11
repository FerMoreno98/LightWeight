using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Commands.TrainingLocations.DeleteTrainingLocation;

public sealed record DeleteTrainingLocationCommand(Guid LocationId, Guid UserId) : ICommand;
