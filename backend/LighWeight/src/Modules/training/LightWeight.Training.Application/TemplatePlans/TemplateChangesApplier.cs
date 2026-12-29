using LightWeight.Training.Application.Exceptions;
using LightWeight.Training.Domain.Aggregates;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Exceptions;
using LightWeight.Training.Domain.Repositories;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.Application.TemplatePlans;

/// <summary>
/// Applies already validated <see cref="TemplateChanges"/> to a template. It saves nothing: if it throws half way,
/// the caller must not save, so either every change is stored or none is
/// </summary>
public sealed class TemplateChangesApplier
{
    private readonly IExerciseRepository _exerciseRepository;

    public TemplateChangesApplier(IExerciseRepository exerciseRepository)
    {
        _exerciseRepository = exerciseRepository;
    }

    public async Task ApplyAsync(TrainingTemplate template, TemplateChanges changes, DateTime now)
    {
        Dictionary<Guid, Exercise> exercises = await GetExercisesAsync(template, changes);
        bool hadSessions = template.TemplateSessions.Count > 0;
        List<TemplateSession> sessionsWithSets = template.TemplateSessions.Where(s => s.TemplateExercises.Count > 0).ToList();

        if(changes.Name is not null)
        {
            template.Rename(changes.Name);
        }
        if(changes.VolumeLandmark is not null)
        {
            template.ChangeVolumeLandmark(Enum.Parse<VolumeLandmarks>(changes.VolumeLandmark, ignoreCase: true));
        }
        ApplyToSets(template, changes, exercises, now);
        ApplyToSessions(template, changes, exercises, now);

        CheckNothingWasLeftEmpty(template, hadSessions, sessionsWithSets);
        // Only when growing, so a template that already was over the maximum can be reduced
        if(changes.AddExercises?.Count > 0 || changes.AddSessions?.Count > 0)
        {
            CheckSize(template);
        }
    }

    private async Task<Dictionary<Guid, Exercise>> GetExercisesAsync(TrainingTemplate template, TemplateChanges changes)
    {
        List<Guid> added = (changes.AddExercises ?? new()).Select(a => a.Exercise.ExerciseId)
            .Concat((changes.AddSessions ?? new()).SelectMany(s => s.Exercises).Select(e => e.ExerciseId))
            .Distinct()
            .ToList();
        IEnumerable<Guid> current = template.TemplateSessions.SelectMany(s => s.TemplateExercises).Select(s => s.ExerciseId);
        Dictionary<Guid, Exercise> exercises = (await _exerciseRepository.GetByIdsAsync(added.Union(current).ToList())).ToDictionary(e => e.Id);
        List<Guid> missing = added.Where(id => !exercises.ContainsKey(id)).ToList();
        if(missing.Count > 0)
        {
            throw new PlannedExercisesNotFoundApplicationException(missing);
        }
        return exercises;
    }

    /// <summary>
    /// The new sets are added before removing any: replacing an exercise of a superset would otherwise leave it
    /// with a single exercise for a moment, which dissolves it, and the place of the replaced sets would be lost
    /// </summary>
    private static void ApplyToSets(TrainingTemplate template, TemplateChanges changes, Dictionary<Guid, Exercise> exercises, DateTime now)
    {
        foreach(var change in changes.UpdateSets ?? new())
        foreach(var setId in change.SetIds)
        {
            UpdateSet(FindSet(template, setId), change, exercises);
        }
        foreach(var superSetId in (changes.RemoveSuperSetIds ?? new()).Distinct())
        {
            TemplateSession session = template.TemplateSessions
                .FirstOrDefault(s => s.TemplateExercises.Any(e => e.SuperSetGroupId == superSetId))
                    ?? throw new SuperSetNotFoundDomainException();
            session.RemoveSuperSet(superSetId);
        }
        foreach(var setIds in changes.CreateSuperSets ?? new())
        {
            FindSessionOfSet(template, setIds[0]).CreateSuperSet(setIds);
        }
        foreach(var order in changes.ReorderSets ?? new())
        {
            FindSession(template, order.TemplateSessionId).ReorderSets(order.TemplateSetIds);
        }
        foreach(var additions in (changes.AddExercises ?? new()).GroupBy(a => a.TemplateSessionId))
        {
            AddExercises(FindSession(template, additions.Key), additions, exercises);
        }
        foreach(var setId in (changes.RemoveSetIds ?? new()).Distinct())
        {
            FindSessionOfSet(template, setId).DeleteTemplateSet(setId, now);
        }
    }

    private static void ApplyToSessions(TrainingTemplate template, TemplateChanges changes, Dictionary<Guid, Exercise> exercises, DateTime now)
    {
        if(changes.ReorderSessions is not null)
        {
            template.ReorderSessions(changes.ReorderSessions);
        }
        foreach(var rename in changes.RenameSessions ?? new())
        {
            FindSession(template, rename.TemplateSessionId).Rename(rename.Name);
        }
        foreach(var session in changes.AddSessions ?? new())
        {
            template.AddSessionTemplate(TemplatePlanBuilder.BuildSession(session, exercises));
        }
        foreach(var sessionId in (changes.RemoveSessionIds ?? new()).Distinct())
        {
            template.DeleteSessionTemplate(FindSession(template, sessionId).Id, now);
        }
    }

    private static void UpdateSet(TemplateSet set, TemplateSetChange change, Dictionary<Guid, Exercise> exercises)
    {
        List<MuscleGroups> aimMuscleGroups = set.AimMuscleGroups;
        if(change.AimMuscleGroups is not null)
        {
            Exercise exercise = exercises.GetValueOrDefault(set.ExerciseId)
                ?? throw new PlannedExercisesNotFoundApplicationException(new[] { set.ExerciseId });
            aimMuscleGroups = TemplatePlanBuilder.ResolveMuscleGroups(change.AimMuscleGroups, exercise);
        }
        set.UpdateSet
        (
            change.MinReps is int min && change.MaxReps is int max ? RepetitionRange.Create(max, min) : set.RepetitionRange,
            change.ExpectedRPE ?? set.ExpectedRPE,
            aimMuscleGroups,
            change.Technique is null ? set.AdvanceTrainingTechniques : ParseTechnique(change.Technique)
        );
    }

    private static AdvanceTrainingTechniques ParseTechnique(string technique)
        => TemplatePlanBuilder.BuildTechnique
        (
            technique.Equals(TemplateSetChange.NoTechnique, StringComparison.OrdinalIgnoreCase) ? null : technique
        );

    private static void AddExercises(TemplateSession session, IEnumerable<TemplateExerciseAddition> additions, Dictionary<Guid, Exercise> exercises)
    {
        var superSets = new Dictionary<string, List<Guid>>(StringComparer.OrdinalIgnoreCase);
        foreach(var addition in additions)
        {
            List<TemplateSet> order = session.TemplateExercises.ToList();
            int position = PositionOf(addition, order);
            List<TemplateSet> newSets = TemplatePlanBuilder.BuildSets(addition.Exercise, exercises[addition.Exercise.ExerciseId]);
            foreach(var set in newSets)
            {
                session.AddSet(set);
            }
            order.InsertRange(position, newSets);
            session.ReorderSets(order.Select(s => s.Id).ToList());

            if(addition.Exercise.SuperSetLabel is string label)
            {
                if(!superSets.TryGetValue(label, out var setIds))
                {
                    superSets[label] = setIds = new();
                }
                setIds.AddRange(newSets.Select(s => s.Id));
            }
        }
        foreach(var (label, setIds) in superSets)
        {
            // The label can be a superset the session already has: its sets and the new ones become one
            List<Guid> current = new();
            if(Guid.TryParse(label, out Guid groupId))
            {
                current = session.TemplateExercises.Where(s => s.SuperSetGroupId == groupId).Select(s => s.Id).ToList();
                if(current.Count == 0)
                {
                    throw new SuperSetNotFoundDomainException();
                }
            }
            session.CreateSuperSet(current.Concat(setIds).ToList());
        }
    }

    private static int PositionOf(TemplateExerciseAddition addition, List<TemplateSet> sets)
    {
        if(addition.BeforeSetId is Guid beforeSetId)
        {
            int index = sets.FindIndex(s => s.Id == beforeSetId);
            return index >= 0 ? index : throw new PlannedSetsNotFoundApplicationException(beforeSetId);
        }
        int last = sets.FindLastIndex(s => s.ExerciseId == addition.Exercise.ExerciseId);
        return last >= 0 ? last + 1 : sets.Count;
    }

    private static void CheckNothingWasLeftEmpty(TrainingTemplate template, bool hadSessions, List<TemplateSession> sessionsWithSets)
    {
        if((hadSessions && template.TemplateSessions.Count == 0) || sessionsWithSets.Any(s => !s.IsDeleted && s.TemplateExercises.Count == 0))
        {
            throw new TemplateChangesLeaveItEmptyApplicationException();
        }
    }

    private static void CheckSize(TrainingTemplate template)
    {
        if(template.TemplateSessions.Count > TemplatePlanValidator.MaxSessions
            || template.TemplateSessions.Sum(s => s.TemplateExercises.Count) > TemplatePlanValidator.MaxSets)
        {
            throw new TemplateTooBigApplicationException(TemplatePlanValidator.MaxSessions, TemplatePlanValidator.MaxSets);
        }
    }

    private static TemplateSession FindSession(TrainingTemplate template, Guid sessionId)
        => template.TemplateSessions.SingleOrDefault(s => s.Id == sessionId)
            ?? throw new TemplateSessionNotFoundApplicationException();

    private static TemplateSession FindSessionOfSet(TrainingTemplate template, Guid setId)
        => template.TemplateSessions.SingleOrDefault(s => s.TemplateExercises.Any(e => e.Id == setId))
            ?? throw new PlannedSetsNotFoundApplicationException(setId);

    private static TemplateSet FindSet(TrainingTemplate template, Guid setId)
        => FindSessionOfSet(template, setId).TemplateExercises.Single(s => s.Id == setId);
}
