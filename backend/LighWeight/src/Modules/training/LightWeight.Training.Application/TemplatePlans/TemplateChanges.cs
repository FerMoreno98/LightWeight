namespace LightWeight.Training.Application.TemplatePlans;

/// <summary>
/// Several changes over an existing template, applied all or none. Whatever is not mentioned stays as it is, and
/// the sets that stay keep their ids: the performed sets reference them
/// </summary>
/// <param name="CreateSuperSets">Each list joins existing sets of one session in a superset</param>
/// <param name="RemoveSuperSetIds">Supersets to separate; their sets stay</param>
/// <param name="ReorderSessions">Every current session exactly once, including the ones removed in the same call</param>
public sealed record TemplateChanges
(
    string? Name = null,
    string? VolumeLandmark = null,
    List<Guid>? RemoveSetIds = null,
    List<TemplateSetChange>? UpdateSets = null,
    List<TemplateExerciseAddition>? AddExercises = null,
    List<TemplateSetsOrder>? ReorderSets = null,
    List<List<Guid>>? CreateSuperSets = null,
    List<Guid>? RemoveSuperSetIds = null,
    List<Guid>? RemoveSessionIds = null,
    List<TemplateSessionRename>? RenameSessions = null,
    List<TemplatePlanSession>? AddSessions = null,
    List<Guid>? ReorderSessions = null
);

/// <summary>The same change for one or more sets. Null fields are not changed</summary>
/// <param name="Technique">DropSet, Cluster, MyoRep, RestPause, or None to remove it</param>
public sealed record TemplateSetChange
(
    List<Guid> SetIds,
    int? MinReps = null,
    int? MaxReps = null,
    decimal? ExpectedRPE = null,
    List<string>? AimMuscleGroups = null,
    string? Technique = null
)
{
    public const string NoTechnique = "None";
}

/// <param name="Exercise">Its SuperSet can be the id of a superset of the session, to join it</param>
/// <param name="BeforeSetId">Null: after the last set of the same exercise, or at the end if the session does not have it</param>
public sealed record TemplateExerciseAddition(Guid TemplateSessionId, TemplatePlanExercise Exercise, Guid? BeforeSetId = null);

/// <param name="TemplateSetIds">Every current set of the session exactly once, including the ones removed in the same call</param>
public sealed record TemplateSetsOrder(Guid TemplateSessionId, List<Guid> TemplateSetIds);

public sealed record TemplateSessionRename(Guid TemplateSessionId, string Name);
