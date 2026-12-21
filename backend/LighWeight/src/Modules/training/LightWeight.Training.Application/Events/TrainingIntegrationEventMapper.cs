using LightWeight.shared.Contracts.Training;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.Application.Events;

/// <summary>
/// Builds the "session finished" integration event from the session and the data it refers to. Pure: everything it
/// needs is passed in, so the domain event handler and the rebuild handler build exactly the same event
/// </summary>
internal static class TrainingIntegrationEventMapper
{
    /// <param name="session">A finished session with its sets</param>
    /// <param name="macrocycle">The macrocycle that contains the week of the session</param>
    /// <param name="exercises">The exercises performed in the session, by id</param>
    /// <param name="plannedSets">The planned sets the session covered (deleted ones included), by id</param>
    /// <param name="locations">Locations referenced by the session (deleted ones included), by id</param>
    public static TrainingSessionFinishedIntegrationEvent SessionFinished
    (
        TrainingSession session,
        Macrocycle macrocycle,
        IReadOnlyDictionary<Guid, Exercise> exercises,
        IReadOnlyDictionary<Guid, PlannedSetData> plannedSets,
        IReadOnlyDictionary<Guid, TrainingLocation> locations,
        DateTime occurredAtUtc
    )
    {
        Mesocycle mesocycle = macrocycle.Mesocycles.Single(m => m.Microcycles.Any(w => w.Id == session.MicrocycleId));
        Microcycle week = mesocycle.Microcycles.Single(w => w.Id == session.MicrocycleId);

        // Main sets come in the order they were registered; each parent is immediately followed by its own mini-sets
        // so history and projections keep mini-sets grouped right after the set they extend
        var miniSetsByParent = session.Sets
            .Where(s => s.ParentSetId is not null)
            .GroupBy(s => s.ParentSetId!.Value)
            .ToDictionary(g => g.Key, g => g.ToList());

        var orderedSets = new List<Set>(session.Sets.Count);
        foreach (Set main in session.Sets.Where(s => s.ParentSetId is null))
        {
            orderedSets.Add(main);
            if (miniSetsByParent.TryGetValue(main.Id, out var minis))
                orderedSets.AddRange(minis);
        }

        List<PerformedSetSnapshot> sets = orderedSets
            .Select((set, index) => SetSnapshot(set, index + 1, exercises, plannedSets))
            .ToList();

        string? locationName = session.LocationId is Guid locationId && locations.TryGetValue(locationId, out var loc)
            ? loc.Name
            : null;

        return new TrainingSessionFinishedIntegrationEvent
        (
            session.Id,
            session.UserId,
            macrocycle.Id,
            mesocycle.Id,
            week.Id,
            week.WeekNumber,
            session.Name,
            session.StartAt,
            session.FinishedAt ?? throw new InvalidOperationException("Only a finished session can be published"),
            session.MotivationLevel,
            session.SleepLevel,
            session.DOMSLevel,
            sets,
            occurredAtUtc,
            session.LocationId,
            locationName
        );
    }

    private static PerformedSetSnapshot SetSnapshot
    (
        Set set,
        int order,
        IReadOnlyDictionary<Guid, Exercise> exercises,
        IReadOnlyDictionary<Guid, PlannedSetData> plannedSets
    )
    {
        exercises.TryGetValue(set.ExerciseId, out Exercise? exercise);
        PlannedSetData? planned = set.TemplateSetId is Guid templateSetId && plannedSets.TryGetValue(templateSetId, out var p) ? p : null;

        return new PerformedSetSnapshot
        (
            set.Id,
            order,
            set.ExerciseId,
            exercise?.Name ?? "?",
            set.Repetitions,
            set.Weight,
            set.RPE,
            set.IsBodyWeight,
            Technique(set.AdvanceTrainingTechniques),
            set.TemplateSetId is not null,
            exercise?.AimMuscleGroups.Select(m => m.ToString()).ToList() ?? [],
            planned?.AimMuscleGroups.Select(m => m.ToString()).ToList(),
            planned?.MinReps,
            planned?.MaxReps
        );
    }

    private static string? Technique(AdvanceTrainingTechniques? techniques)
        => techniques switch
        {
            { IsDropSet: true } => "DropSet",
            { IsCluster: true } => "Cluster",
            { IsMyoRep: true } => "MyoRep",
            { IsRestPause: true } => "RestPause",
            _ => null
        };
}
