namespace LightWeight.Training.Api.DTOs;

/// <param name="TemplateSetId">Planned set it covers, null for an extra set</param>
/// <param name="SuperSetGroupId">Superset it was performed in (planned, improvised or none)</param>
/// <param name="ParentSetId">Main set ID when registering a mini-set (drop, myo-rep, rest-pause)</param>
public sealed record RegisterSetRequest
(
    Guid ExerciseId,
    Guid? TemplateSetId,
    int Repetitions,
    decimal Weight,
    decimal RPE,
    bool IsBodyWeight,
    Guid? SuperSetGroupId,
    Guid? ParentSetId = null
);

public sealed record AssignSuperSetRequest(List<Guid> SetIds, Guid? SuperSetGroupId);

public sealed record CreateTemplateSuperSetRequest(List<Guid> TemplateSetIds);

/// <summary>Every active planned set of the session, in the new order</summary>
public sealed record ReorderTemplateSetsRequest(List<Guid> TemplateSetIds);

public sealed record UpdateSetRequest
(
    Guid ExerciseId,
    int Repetitions,
    decimal Weight,
    decimal RPE,
    bool IsBodyWeight
);
