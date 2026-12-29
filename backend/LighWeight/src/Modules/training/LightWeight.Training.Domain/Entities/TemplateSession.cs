using LightWeight.shared.BuildingBlocks;
using LightWeight.Training.Domain.Enum;
using LightWeight.Training.Domain.Exceptions;

namespace LightWeight.Training.Domain.Entities;

public sealed class TemplateSession : Entity<Guid>
{
    /// <summary>Name of the template session (e.g. "Push A", "Upper")</summary>
    public string Name{get; private set;}
    private List<TemplateSet> _templateExercises = new();
    /// <summary>Soft delete flag: deleted sessions are kept so performed sessions can still reference them</summary>
    public bool IsDeleted { get; private set; }
    /// <summary>Date the session was soft deleted (null while active)</summary>
    public DateTime? DeletedAt { get; private set; }
    /// <summary>
    /// Position inside its template (1, 2...). Assigned by the template when the session is added, so the order
    /// does not depend on the ids (several ids created in the same millisecond do not sort in creation order)
    /// </summary>
    public int Order { get; private set; }

    private TemplateSession
    (
        Guid Id,
        string name
    ) : base(Id)
    {
        Name = name;
    }

    /// <summary>Planned sets for this session in their order (soft deleted sets are excluded)</summary>
    public IReadOnlyCollection<TemplateSet> TemplateExercises => _templateExercises.Where(s => !s.IsDeleted).OrderBy(s => s.Order).ToList().AsReadOnly();

    /// <summary>Creates a new template session</summary>
    /// <param name="name">Session name</param>
    public static TemplateSession Create
    (
        string name
    )
    {
        if(string.IsNullOrWhiteSpace(name))
            throw new SessionNameEmptyDomainException();
        return new TemplateSession
        (
            Guid.CreateVersion7(),
            name.Trim()
        );
    }

    /// <summary>Changes the name of the session</summary>
    /// <param name="name">New name</param>
    public void Rename(string name)
    {
        if(string.IsNullOrWhiteSpace(name))
            throw new SessionNameEmptyDomainException();
        Name = name.Trim();
    }

    /// <summary>Adds a planned set at the end of the session</summary>
    public void AddSet(TemplateSet set)
    {
        // Deleted sets count too, so an order is never reused
        int nextOrder = _templateExercises.Count == 0 ? 1 : _templateExercises.Max(s => s.Order) + 1;
        set.SetOrder(nextOrder);
        _templateExercises.Add(set);
    }

    /// <summary>
    /// Changes the order of the planned sets of this session (e.g. dragging an exercise or a superset).
    /// Supersets are kept: they are identified by their SuperSetGroupId, not by being next to each other.
    /// Deleted sets keep their old order, which is harmless: they are never shown and new sets go after all of them
    /// </summary>
    /// <param name="templateSetIds">Every active set of this session exactly once, in the new order</param>
    public void ReorderSets(IReadOnlyList<Guid> templateSetIds)
    {
        IReadOnlyCollection<TemplateSet> active = TemplateExercises;
        if (templateSetIds.Count != active.Count || templateSetIds.Distinct().Count() != templateSetIds.Count)
            throw new InvalidSetOrderDomainException();
        Dictionary<Guid, TemplateSet> byId = active.ToDictionary(s => s.Id);
        if (templateSetIds.Any(id => !byId.ContainsKey(id)))
            throw new InvalidSetOrderDomainException();

        for (int i = 0; i < templateSetIds.Count; i++)
            byId[templateSetIds[i]].SetOrder(i + 1);
    }

    /// <summary>Sets the position of the session inside its template. Only the TrainingTemplate decides it</summary>
    internal void SetOrder(int order)
    {
        Order = order;
    }

    public Dictionary<MuscleGroups,int> GetNumberOfSeriesPerGroupPerSession()
    {
        var NumberOfSeries = new Dictionary<MuscleGroups,int>();
        foreach(var sets in TemplateExercises)
        {
            foreach(var musclegroup in sets.AimMuscleGroups)
            {
                NumberOfSeries[musclegroup] = NumberOfSeries.GetValueOrDefault(musclegroup) + 1;
            }
        }
        return NumberOfSeries;

    }
    /// <summary>Soft deletes a planned set of this session</summary>
    /// <param name="TemplateSetId">Set to delete</param>
    /// <param name="now">Deletion timestamp</param>
    public void DeleteTemplateSet(Guid TemplateSetId, DateTime now)
    {
       TemplateSet? set = _templateExercises.SingleOrDefault(e => e.Id == TemplateSetId && !e.IsDeleted)
       ?? throw new SetNotFoundDomainException();
       set.MarkAsDeleted(now);
       if (set.SuperSetGroupId is Guid superSetGroupId)
           DissolveIfSingleExercise(superSetGroupId);
    }

    /// <summary>
    /// Joins planned sets in a superset: they are performed alternating their exercises, round by round
    /// (round r = the r-th set of each exercise). Sets that were in another superset leave it
    /// </summary>
    /// <param name="templateSetIds">Active sets of this session. They must cover at least two different exercises</param>
    /// <returns>The id of the new superset</returns>
    public Guid CreateSuperSet(IReadOnlyCollection<Guid> templateSetIds)
    {
        List<TemplateSet> sets = templateSetIds
            .Distinct()
            .Select(id => TemplateExercises.SingleOrDefault(s => s.Id == id) ?? throw new SetNotFoundDomainException())
            .ToList();
        if (sets.Select(s => s.ExerciseId).Distinct().Count() < 2)
            throw new SuperSetNeedsTwoExercisesDomainException();

        List<Guid> previousGroups = sets
            .Select(s => s.SuperSetGroupId)
            .OfType<Guid>()
            .Distinct()
            .ToList();
        Guid superSetGroupId = Guid.CreateVersion7();
        foreach (var set in sets)
            set.SetSuperSet(superSetGroupId);
        // A superset that loses sets may be left with a single exercise, which is no longer a superset
        foreach (var previous in previousGroups)
            DissolveIfSingleExercise(previous);
        return superSetGroupId;
    }

    /// <summary>Separates a superset: its sets become normal sets again</summary>
    /// <param name="superSetGroupId">Superset of this session</param>
    public void RemoveSuperSet(Guid superSetGroupId)
    {
        List<TemplateSet> sets = TemplateExercises.Where(s => s.SuperSetGroupId == superSetGroupId).ToList();
        if (sets.Count == 0)
            throw new SuperSetNotFoundDomainException();
        foreach (var set in sets)
            set.SetSuperSet(null);
    }

    private void DissolveIfSingleExercise(Guid superSetGroupId)
    {
        List<TemplateSet> sets = TemplateExercises.Where(s => s.SuperSetGroupId == superSetGroupId).ToList();
        if (sets.Select(s => s.ExerciseId).Distinct().Count() < 2)
            foreach (var set in sets)
                set.SetSuperSet(null);
    }

    /// <summary>Marks the session and all its sets as deleted without removing them from the database</summary>
    /// <param name="now">Deletion timestamp</param>
    internal void MarkAsDeleted(DateTime now)
    {
        if (IsDeleted) return;
        IsDeleted = true;
        DeletedAt = now;
        foreach (var set in _templateExercises)
            set.MarkAsDeleted(now);
    }

    /// <summary>Creates a copy of this session and its active sets with new ids, keeping the order of the sets</summary>
    internal TemplateSession Duplicate()
    {
        var copy = Create(Name);
        // Original superset group id -> new group id, shared by all the sets of this session
        // so the sets that formed a superset keep forming one in the copy
        var superSetMap = new Dictionary<Guid, Guid>();
        foreach (var set in TemplateExercises)
            copy.AddSet(set.Duplicate(superSetMap));
        return copy;
    }
}