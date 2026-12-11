using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.Uow;

namespace LightWeight.Training.Application.Commands.TrainingSessions.ChangeTrainingSessionLocation;

public sealed class ChangeTrainingSessionLocationCommandHandler : ICommandHandler<ChangeTrainingSessionLocationCommand>
{
    private readonly ITrainingSessionRepository _sessions;
    private readonly ITrainingLocationRepository _locations;
    private readonly ITrainingUnitOfWork _uow;

    public ChangeTrainingSessionLocationCommandHandler
    (
        ITrainingSessionRepository sessions,
        ITrainingLocationRepository locations,
        ITrainingUnitOfWork uow
    )
    {
        _sessions = sessions;
        _locations = locations;
        _uow = uow;
    }

    public async Task HandleAsync(ChangeTrainingSessionLocationCommand command, CancellationToken ct = default)
    {
        TrainingSession session = await _sessions.GetByIdAsync(command.TrainingSessionId)
            ?? throw new TrainingSessionNotFoundApplicationException();
        if (session.UserId != command.UserId)
            throw new UnauthorizedAccessException();

        if (command.LocationId is Guid locationId)
        {
            TrainingLocation location = await _locations.GetByIdAsync(locationId)
                ?? throw new TrainingLocationNotFoundApplicationException();
            if (location.UserId != command.UserId)
                throw new UnauthorizedAccessException();
        }

        session.ChangeLocation(command.LocationId);
        await _uow.SaveChangesAsync(ct);
    }
}
