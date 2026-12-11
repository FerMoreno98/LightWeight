using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;

namespace LightWeight.Training.Application.Commands.TrainingLocations.CreateTrainingLocation;

public sealed class CreateTrainingLocationCommandHandler : ICommandHandler<CreateTrainingLocationCommand, Guid>
{
    private readonly ITrainingLocationRepository _locations;
    private readonly ITrainingUnitOfWork _uow;

    public CreateTrainingLocationCommandHandler(ITrainingLocationRepository locations, ITrainingUnitOfWork uow)
    {
        _locations = locations;
        _uow = uow;
    }

    public async Task<Guid> HandleAsync(CreateTrainingLocationCommand command, CancellationToken ct = default)
    {
        string name = command.Name.Trim();
        if (await _locations.ExistsActiveByNameAsync(command.UserId, name))
            throw new TrainingLocationAlreadyExistsApplicationException();

        TrainingLocation location = TrainingLocation.Create(command.UserId, name);
        await _locations.AddAsync(location, ct);
        await _uow.SaveChangesAsync(ct);
        return location.Id;
    }
}
