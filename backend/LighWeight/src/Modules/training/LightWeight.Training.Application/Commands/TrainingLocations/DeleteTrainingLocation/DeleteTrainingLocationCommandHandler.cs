using LightWeight.shared.Mediator;
using LightWeight.shared.Types;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;

namespace LightWeight.Training.Application.Commands.TrainingLocations.DeleteTrainingLocation;

public sealed class DeleteTrainingLocationCommandHandler : ICommandHandler<DeleteTrainingLocationCommand>
{
    private readonly ITrainingLocationRepository _locations;
    private readonly ITrainingUnitOfWork _uow;
    private readonly IClock _clock;

    public DeleteTrainingLocationCommandHandler(ITrainingLocationRepository locations, ITrainingUnitOfWork uow, IClock clock)
    {
        _locations = locations;
        _uow = uow;
        _clock = clock;
    }

    public async Task HandleAsync(DeleteTrainingLocationCommand command, CancellationToken ct = default)
    {
        TrainingLocation location = await _locations.GetByIdAsync(command.LocationId)
            ?? throw new TrainingLocationNotFoundApplicationException();
        if (location.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        location.Delete(_clock.UtcNow);
        await _uow.SaveChangesAsync(ct);
    }
}
