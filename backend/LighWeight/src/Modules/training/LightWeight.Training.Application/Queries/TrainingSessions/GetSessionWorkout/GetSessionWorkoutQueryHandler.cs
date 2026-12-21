using LightWeight.shared.Mediator;
using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Repositories;

namespace LightWeight.Training.Application.Queries.TrainingSessions.GetSessionWorkout;

public sealed class GetSessionWorkoutQueryHandler : IQueryHandler<GetSessionWorkoutQuery, GetSessionWorkoutResponse>
{
    private readonly ITrainingSessionRepository _trainingSessionRepository;
    private readonly IMacrocycleRepository _macrocycleRepository;
    private readonly IProgramRepository _programRepository;
    private readonly IExerciseRepository _exerciseRepository;
    private readonly ITrainingLocationRepository _locationRepository;

    public GetSessionWorkoutQueryHandler
    (
        ITrainingSessionRepository trainingSessionRepository,
        IMacrocycleRepository macrocycleRepository,
        IProgramRepository programRepository,
        IExerciseRepository exerciseRepository,
        ITrainingLocationRepository locationRepository
    )
    {
        _trainingSessionRepository = trainingSessionRepository;
        _macrocycleRepository = macrocycleRepository;
        _programRepository = programRepository;
        _exerciseRepository = exerciseRepository;
        _locationRepository = locationRepository;
    }

    public async Task<GetSessionWorkoutResponse> HandleAsync(GetSessionWorkoutQuery query, CancellationToken ct = default)
    {
        Program program = await _programRepository.GetByTemplateSessionIdAsync(query.TemplateSessionId)
            ?? throw new TemplateSessionNotFoundApplicationException();
        if(program.UserId != query.UserId)
        {
            throw new UnauthorizedAccessException();
        }

        Macrocycle? macrocycle = await _macrocycleRepository.GetActiveOfAUserAsync(query.UserId);
        Microcycle? week = macrocycle?.ActiveMicrocycle;
        if(week is null)
        {
            return new GetSessionWorkoutResponse(false, null);
        }

        bool belongsToWeek = program.trainingTemplates.Any(t =>
            t.Id == week.TrainingTemplateId && t.TemplateSessions.Any(s => s.Id == query.TemplateSessionId));
        TrainingSession? session = await _trainingSessionRepository.GetByMicrocycleAndTemplateSessionAsync(week.Id, query.TemplateSessionId);
        if(session is null)
        {
            Guid? suggestedLocationId = null;
            if (belongsToWeek)
            {
                Guid? lastLocationId = await _trainingSessionRepository.GetLastLocationIdOfAUserAsync(query.UserId);
                // Only suggest the previous location if it is still active (not soft deleted)
                if (lastLocationId is Guid locId && await _locationRepository.GetByIdAsync(locId) is not null)
                    suggestedLocationId = locId;
            }
            return new GetSessionWorkoutResponse(belongsToWeek, null, suggestedLocationId);
        }

        Dictionary<Guid, string> exerciseNames = (await _exerciseRepository.GetByIdsAsync(session.Sets.Select(s => s.ExerciseId)))
            .ToDictionary(e => e.Id, e => e.Name);

        string? locationName = null;
        if (session.LocationId is Guid sessionLocationId)
        {
            var locations = await _locationRepository.GetByIdsIncludingDeletedAsync([sessionLocationId]);
            locationName = locations.SingleOrDefault()?.Name;
        }

        return new GetSessionWorkoutResponse
        (
            false,
            new WorkoutSessionResponse
            (
                session.Id,
                session.StartAt,
                session.FinishedAt,
                session.Duration,
                session.MotivationLevel,
                session.SleepLevel,
                session.DOMSLevel,
                session.Comments,
                session.Sets
                    .Select(s => new WorkoutSetResponse
                    (
                        s.Id,
                        s.ExerciseId,
                        exerciseNames.GetValueOrDefault(s.ExerciseId, string.Empty),
                        s.TemplateSetId,
                        s.Repetitions,
                        s.Weight,
                        s.RPE,
                        s.IsBodyWeight,
                        s.SuperSetGroupId,
                        s.ParentSetId
                    ))
                    .ToList(),
                session.LocationId,
                locationName
            )
        );
    }
}
