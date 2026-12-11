using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;

namespace LightWeight.Training.Application.Commands.TrainingLocations.RenameTrainingLocation;

public sealed class RenameTrainingLocationCommandHandler : ICommandHandler<RenameTrainingLocationCommand>
{
    private readonly ITrainingLocationRepository _locations;
    private readonly ITrainingUnitOfWork _uow;

    public RenameTrainingLocationCommandHandler(ITrainingLocationRepository locations, ITrainingUnitOfWork uow)
    {
        _locations = locations;
        _uow = uow;
    }

    public async Task HandleAsync(RenameTrainingLocationCommand command, CancellationToken ct = default)
    {
        TrainingLocation location = await _locations.GetByIdAsync(command.LocationId)
            ?? throw new TrainingLocationNotFoundApplicationException();
        if (location.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        string name = command.Name.Trim();
        if (await _locations.ExistsActiveByNameAsync(command.UserId, name, excludeLocationId: location.Id))
            throw new TrainingLocationAlreadyExistsApplicationException();

        location.Rename(name);
        await _uow.SaveChangesAsync(ct);
    }
}
