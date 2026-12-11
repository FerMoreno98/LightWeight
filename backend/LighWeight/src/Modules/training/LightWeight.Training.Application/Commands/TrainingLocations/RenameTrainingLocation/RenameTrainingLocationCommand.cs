using LightWeight.shared.Mediator;

namespace LightWeight.Training.Application.Commands.TrainingLocations.RenameTrainingLocation;

public sealed record RenameTrainingLocationCommand(Guid LocationId, Guid UserId, string Name) : ICommand;
