using LightWeight.shared.BuildingBlocks;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Events;
using LightWeight.Training.Domain.Exceptions;
using LightWeight.Training.Domain.ValueObjects;

namespace LightWeight.Training.Domain.Aggregates;

/// <summary>
/// A session actually performed by the user during a week, usually following a session of the week's template.
/// Its sets record what was really done, so they can follow the plan, replace its exercise or be extra sets
/// </summary>
public sealed class TrainingSession : AggregateRoot<Guid>
{
    /// <summary>Parent microcycle ID</summary>
    public Guid MicrocycleId{get;private set;}
    public Guid UserId{get;private set;}
    /// <summary>Name of the session (e.g. "Push A", "Upper")</summary>
    public string Name{get; private set;}
    /// <summary>Date and time the session started</summary>
    public DateTime StartAt {get; private set;}
    /// <summary>Date and time the session was finished (null while in progress)</summary>
    public DateTime? FinishedAt {get; private set;}
    /// <summary>Whether the session has been finished. A finished session is read only</summary>
    public bool IsFinished => FinishedAt is not null;
    /// <summary>Total duration of the session (zero while in progress)</summary>
    public TimeSpan Duration {get; private set;}
    /// <summary>Optional notes about the session</summary>
    public string? Comments{get;private set;}
    /// <summary>Motivation level recorded at the start (1-10)</summary>
    public int MotivationLevel{get; private set;}
    /// <summary>Sleep quality before the session (1-10)</summary>
    public int SleepLevel{get; private set;}
    /// <summary>Delayed onset muscle soreness level (1-10)</summary>
    public int DOMSLevel{get; private set;}
    /// <summary>Session of the template this session follows</summary>
    public Guid? TemplateSessionId{get; private set;}
    /// <summary>Optional gym/place where the session was performed</summary>
    public Guid? LocationId { get; private set; }

    private List<Set> _sets = new();

    private TrainingSession
    (
        Guid Id,
        Guid microcycleId,
        Guid userId,
        string name,
        DateTime startAt,
        TimeSpan duration,
        string? comments,
        int motivationLevel,
        int sleepLevel,
        int dOMSLevel,
        Guid? templateSessionId,
        Guid? locationId
    ) : base(Id)
    {
        MicrocycleId = microcycleId;
        UserId = userId;
        Name = name;
        StartAt = startAt;
        Duration = duration;
        Comments = comments;
        MotivationLevel = motivationLevel;
        SleepLevel = sleepLevel;
        DOMSLevel = dOMSLevel;
        TemplateSessionId = templateSessionId;
        LocationId = locationId;
    }

    /// <summary>Sets registered in this session, in the order they were performed</summary>
    public IReadOnlyCollection<Set> Sets => _sets.AsReadOnly();

    /// <summary>Starts a new training session</summary>
    /// <param name="microcycleId">Week the session belongs to</param>
    /// <param name="userId">Owner ID</param>
    /// <param name="name">Session name</param>
    /// <param name="now">Start timestamp</param>
    /// <param name="comments">Optional notes</param>
    /// <param name="motivationLevel">Motivation (1-10)</param>
    /// <param name="sleepLevel">Sleep quality (1-10)</param>
    /// <param name="dOMSLevel">DOMS level (1-10)</param>
    /// <param name="TemplateSessionId">Session of the template it follows</param>
    /// <param name="LocationId">Optional gym/place where the session is performed</param>
    public static TrainingSession Create
    (
        Guid microcycleId,
        Guid userId,
        string name,
        DateTime now,
        string? comments,
        int motivationLevel,
        int sleepLevel,
        int dOMSLevel,
        Guid? TemplateSessionId = null,
        Guid? LocationId = null
    )
    {
        if(userId == Guid.Empty)
            throw new UserIdEmptyDomainException();
        if(string.IsNullOrWhiteSpace(name))
            throw new NameEmptyDomainException();
        return new TrainingSession
        (
            Guid.CreateVersion7(),
            microcycleId,
            userId,
            name,
            now,
            TimeSpan.Zero,
            comments,
            motivationLevel,
            sleepLevel,
            dOMSLevel,
            TemplateSessionId,
            LocationId
        );
    }

    /// <summary>Changes or clears the location while the session is still in progress</summary>
    public void ChangeLocation(Guid? locationId)
    {
        EnsureInProgress();
        LocationId = locationId;
    }

    /// <summary>Finishes the session and calculates its total duration</summary>
    /// <param name="now">Completion timestamp</param>
    public void Finish(DateTime now)
    {
        EnsureInProgress();
        FinishedAt = now;
        Duration = now - StartAt;
        RaiseDomainEvent(new TrainingSessionFinishedDomainEvent(Id, UserId, MicrocycleId, now));
    }

    /// <summary>
    /// Checks the session can be discarded (deleted with its sets). Only a session in progress can be discarded:
    /// a finished one is part of the history and may have completed its week
    /// </summary>
    public void EnsureCanBeDiscarded()
    {
        EnsureInProgress();
    }

    /// <summary>Registers a performed set (or a mini-set of an existing main set) in this session</summary>
    /// <param name="exerciseId">Exercise actually performed (it may replace the planned one; ignored for mini-sets which inherit their parent's exercise)</param>
    /// <param name="templateSetId">Planned set it covers, null for an extra set (ignored for mini-sets which inherit their parent's planned set)</param>
    /// <param name="advanceTrainingTechniques">Technique applied (copied from the planned set; ignored for mini-sets which inherit their parent's technique)</param>
    /// <param name="superSetGroupId">Superset it was performed in: the planned one, one improvised in the session or none</param>
    /// <param name="repetitions">Reps completed</param>
    /// <param name="weight">Load in kg</param>
    /// <param name="rpe">RPE (1-10). Mini-sets are always taken to failure (RPE 10)</param>
    /// <param name="isBodyWeight">Whether it was bodyweight only</param>
    /// <param name="parentSetId">Main set ID when registering a mini-set (drop set, myo-rep, rest-pause)</param>
    /// <returns>The new set</returns>
    public Set RegisterSet
    (
        Guid exerciseId,
        Guid? templateSetId,
        AdvanceTrainingTechniques advanceTrainingTechniques,
        Guid? superSetGroupId,
        int repetitions,
        decimal weight,
        decimal rpe,
        bool isBodyWeight,
        Guid? parentSetId = null
    )
    {
        EnsureInProgress();
        if (parentSetId is Guid pid)
        {
            Set parent = GetSet(pid);
            if (parent.IsMiniSet || !parent.AdvanceTrainingTechniques.SupportsMiniSets)
                throw new MiniSetNotSupportedDomainException();

            // Mini-sets are always taken to failure (RPE 10) and inherit the exercise, technique, superset and planned set of their parent
            Set miniSet = Set.Create
            (
                parent.ExerciseId,
                repetitions,
                isBodyWeight,
                parent.AdvanceTrainingTechniques,
                weight,
                Set.MaxRPE,
                parent.SuperSetGroupId,
                parent.TemplateSetId,
                parent.Id
            );
            _sets.Add(miniSet);
            return miniSet;
        }

        // A planned set is covered by at most one main set: to change it the registered set is updated
        if(templateSetId is not null && _sets.Any(s => s.TemplateSetId == templateSetId && s.ParentSetId is null))
            throw new TemplateSetAlreadyRegisteredDomainException();
        Set set = Set.Create
        (
            exerciseId,
            repetitions,
            isBodyWeight,
            advanceTrainingTechniques,
            weight,
            rpe,
            superSetGroupId,
            templateSetId
        );
        _sets.Add(set);
        return set;
    }

    /// <summary>Corrects a registered set, including the exercise performed. Mini-sets keep their parent's exercise and RPE 10</summary>
    public void UpdateSet(Guid setId, Guid exerciseId, int repetitions, decimal weight, decimal rpe, bool isBodyWeight)
    {
        EnsureInProgress();
        Set set = GetSet(setId);
        if (set.IsMiniSet)
        {
            set.Update(set.ExerciseId, repetitions, weight, Set.MaxRPE, isBodyWeight);
            return;
        }

        bool exerciseChanged = set.ExerciseId != exerciseId;
        set.Update(exerciseId, repetitions, weight, rpe, isBodyWeight);
        if (exerciseChanged)
        {
            foreach (var child in _sets.Where(s => s.ParentSetId == set.Id))
                child.ChangeExercise(exerciseId);
        }
    }

    /// <summary>
    /// Joins registered sets in a superset or separates them (null). Supersets of real sets are decided while training,
    /// so they are not required to have two exercises yet: the next sets may be registered later
    /// </summary>
    /// <param name="setIds">Registered sets of this session</param>
    /// <param name="superSetGroupId">Superset to put them in, null to separate them</param>
    public void AssignSuperSet(IReadOnlyCollection<Guid> setIds, Guid? superSetGroupId)
    {
        EnsureInProgress();
        List<Set> sets = setIds.Distinct().Select(GetSet).ToList();
        HashSet<Guid> parentIds = sets.Select(s => s.Id).ToHashSet();
        foreach (var set in sets)
            set.SetSuperSet(superSetGroupId);
        foreach (var child in _sets.Where(s => s.ParentSetId is Guid p && parentIds.Contains(p)))
            child.SetSuperSet(superSetGroupId);
    }

    /// <summary>Removes a registered set (and its mini-sets, if it is a main set)</summary>
    public void RemoveSet(Guid setId)
    {
        EnsureInProgress();
        Set set = GetSet(setId);
        _sets.RemoveAll(s => s.Id == set.Id || s.ParentSetId == set.Id);
    }

    private Set GetSet(Guid setId)
    {
        return _sets.SingleOrDefault(s => s.Id == setId)
            ?? throw new PerformedSetNotFoundDomainException();
    }

    private void EnsureInProgress()
    {
        if(IsFinished)
            throw new TrainingSessionFinishedDomainException();
    }
}
