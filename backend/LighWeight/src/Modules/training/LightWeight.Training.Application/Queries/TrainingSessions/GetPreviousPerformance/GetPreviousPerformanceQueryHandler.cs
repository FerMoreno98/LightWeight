using LightWeight.shared.Mediator;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Repositories;

namespace LightWeight.Training.Application.Queries.TrainingSessions.GetPreviousPerformance;

public sealed class GetPreviousPerformanceQueryHandler : IQueryHandler<GetPreviousPerformanceQuery, List<GetPreviousPerformanceResponse>>
{
    private readonly ITrainingSessionRepository _trainingSessionRepository;
    private readonly IMacrocycleRepository _macrocycleRepository;
    private readonly ITrainingLocationRepository _locationRepository;

    public GetPreviousPerformanceQueryHandler
    (
        ITrainingSessionRepository trainingSessionRepository,
        IMacrocycleRepository macrocycleRepository,
        ITrainingLocationRepository locationRepository
    )
    {
        _trainingSessionRepository = trainingSessionRepository;
        _macrocycleRepository = macrocycleRepository;
        _locationRepository = locationRepository;
    }

    public async Task<List<GetPreviousPerformanceResponse>> HandleAsync(GetPreviousPerformanceQuery query, CancellationToken ct = default)
    {
        // Only the weeks of the user's active macrocycle are searched, so the data is always the user's own
        Macrocycle? macrocycle = await _macrocycleRepository.GetActiveOfAUserAsync(query.UserId);
        if(macrocycle is null || query.ExerciseIds.Count == 0)
        {
            return new();
        }
        List<Guid> microcycleIds = macrocycle.Mesocycles
            .SelectMany(m => m.Microcycles)
            .Select(m => m.Id)
            .ToList();

        List<ExercisePerformance> performances = await _trainingSessionRepository.GetLastSetsOfExercisesAsync
        (
            microcycleIds,
            query.ExerciseIds,
            query.ExcludeSessionId,
            query.Before
        );

        var selected = performances
            .GroupBy(p => p.ExerciseId)
            .Select(group =>
            {
                if (query.LocationId is Guid requestedLocation)
                {
                    ExercisePerformance? sameLocation = group
                        .Where(p => p.LocationId == requestedLocation)
                        .MaxBy(p => p.PerformedAt);
                    if (sameLocation is not null)
                        return (Performance: sameLocation, IsFromOtherLocation: false);

                    return (Performance: group.MaxBy(p => p.PerformedAt)!, IsFromOtherLocation: true);
                }

                return (Performance: group.MaxBy(p => p.PerformedAt)!, IsFromOtherLocation: false);
            })
            .ToList();

        List<Guid> locationIds = selected
            .Where(s => s.Performance.LocationId is not null)
            .Select(s => s.Performance.LocationId!.Value)
            .Distinct()
            .ToList();

        Dictionary<Guid, string> locationNames = locationIds.Count == 0
            ? new()
            : (await _locationRepository.GetByIdsIncludingDeletedAsync(locationIds))
                .ToDictionary(l => l.Id, l => l.Name);

        return selected
            .Select(s => new GetPreviousPerformanceResponse
            (
                s.Performance.ExerciseId,
                s.Performance.PerformedAt,
                s.Performance.Sets.Select(set => new PreviousSetResponse(
                    set.Repetitions,
                    set.Weight,
                    set.RPE,
                    set.IsBodyWeight,
                    set.MiniSets is { Count: > 0 } minis
                        ? minis.Select(m => new PreviousMiniSetResponse(m.Repetitions, m.Weight, m.RPE, m.IsBodyWeight)).ToList()
                        : null
                )).ToList(),
                s.Performance.LocationId,
                s.Performance.LocationId is Guid locId ? locationNames.GetValueOrDefault(locId) : null,
                s.IsFromOtherLocation
            ))
            .ToList();
    }
}
