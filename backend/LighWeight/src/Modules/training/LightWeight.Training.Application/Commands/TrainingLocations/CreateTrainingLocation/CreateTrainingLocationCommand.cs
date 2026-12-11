using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Commands.TrainingLocations.CreateTrainingLocation;

public sealed record CreateTrainingLocationCommand(Guid UserId, string Name) : ICommand<Guid>;
