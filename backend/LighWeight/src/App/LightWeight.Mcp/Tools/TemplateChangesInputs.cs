using System.ComponentModel;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Mcp.Tools;

/// <summary>What the AI sends to edit a template. The descriptions are part of the schema of the tool</summary>
public sealed record TemplateChangesInput
{
    [Description("New name of the template.")]
    public string? Name { get; init; }

    [Description("New landmark label: MV, MEV, MAV or MRV.")]
    public string? VolumeLandmark { get; init; }

    [Description("IDs of the sets to remove. To remove an exercise, send all its sets.")]
    public List<Guid>? RemoveSetIds { get; init; }

    [Description("Changes to existing sets. They cannot change the exercise: for that, remove the sets and add the new exercise in the same call.")]
    public List<SetChangeInput>? UpdateSets { get; init; }

    [Description("Sets to add to existing sessions, also more sets of an exercise the session already has.")]
    public List<ExerciseAdditionInput>? AddExercises { get; init; }

    [Description("New order of the sets of a session.")]
    public List<SetsOrderInput>? ReorderSets { get; init; }

    [Description("Supersets to create with existing sets: each one is a list of set IDs of the same session, with at least two different exercises.")]
    public List<List<Guid>>? CreateSuperSets { get; init; }

    [Description("superSetGroupId of the supersets to separate. Their sets stay as normal sets.")]
    public List<Guid>? RemoveSuperSetIds { get; init; }

    [Description("IDs of the sessions to remove with all their sets.")]
    public List<Guid>? RemoveSessionIds { get; init; }

    [Description("Sessions to rename.")]
    public List<SessionRenameInput>? RenameSessions { get; init; }

    [Description("New sessions, added at the end of the template.")]
    public List<TemplateSessionInput>? AddSessions { get; init; }

    [Description("New order: the ID of every current session exactly once, including the ones removed in this call but not the ones added.")]
    public List<Guid>? ReorderSessions { get; init; }

    internal TemplateChanges ToChanges() => new
    (
        Name,
        OptionalInput.Normalize(VolumeLandmark),
        RemoveSetIds,
        UpdateSets?.Select(c => c is null ? null! : new TemplateSetChange(c.SetIds, c.MinReps, c.MaxReps, c.ExpectedRpe, c.AimMuscleGroups, OptionalInput.Normalize(c.Technique))).ToList(),
        AddExercises?.Select(a => a is null ? null! : new TemplateExerciseAddition(a.SessionId, a.Exercise?.ToPlan()!, a.BeforeSetId)).ToList(),
        ReorderSets?.Select(o => o is null ? null! : new TemplateSetsOrder(o.SessionId, o.SetIds)).ToList(),
        CreateSuperSets,
        RemoveSuperSetIds,
        RemoveSessionIds,
        RenameSessions?.Select(r => r is null ? null! : new TemplateSessionRename(r.SessionId, r.Name)).ToList(),
        AddSessions?.Select(s => s?.ToPlan()!).ToList(),
        ReorderSessions
    );
}

public sealed record SetChangeInput
{
    [Description("IDs of the sets that receive this same change.")]
    public required List<Guid> SetIds { get; init; }

    [Description("New lower end of the repetition range. Send it together with maxReps.")]
    public int? MinReps { get; init; }

    [Description("New upper end of the repetition range. Send it together with minReps.")]
    public int? MaxReps { get; init; }

    [Description("New target RPE, 1 to 10.")]
    public decimal? ExpectedRpe { get; init; }

    [Description("New muscle groups the sets count for, among the primary and secondary ones of the exercise.")]
    public List<string>? AimMuscleGroups { get; init; }

    [Description("DropSet, Cluster, MyoRep, RestPause, or None to remove the current one.")]
    public string? Technique { get; init; }
}

public sealed record ExerciseAdditionInput
{
    [Description("ID of the existing session that receives the sets.")]
    public required Guid SessionId { get; init; }

    [Description("The sets to add. Its superSet can also be the superSetGroupId of an existing superset of the session, to join it.")]
    public required TemplateExerciseInput Exercise { get; init; }

    [Description("Optional ID of the set of that session the new ones go before; it can be one removed in this call, to take its place. " +
        "Omit it to put them after the other sets of the same exercise, or at the end.")]
    public Guid? BeforeSetId { get; init; }
}

public sealed record SetsOrderInput
{
    [Description("ID of the session.")]
    public required Guid SessionId { get; init; }

    [Description("ID of every current set of the session exactly once, in the new order, including the ones removed in this call but not the ones added.")]
    public required List<Guid> SetIds { get; init; }
}

public sealed record SessionRenameInput
{
    [Description("ID of the session.")]
    public required Guid SessionId { get; init; }

    [Description("New name. Max 100 characters.")]
    public required string Name { get; init; }
}
