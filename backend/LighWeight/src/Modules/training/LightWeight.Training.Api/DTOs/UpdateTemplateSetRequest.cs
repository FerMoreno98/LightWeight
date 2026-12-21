namespace LightWeight.Training.Api.DTOs;

public sealed record UpdateTemplateSetRequest
(
    Guid TemplateSessionId,
    Guid SetId,
    int Min,
    int Max,
    bool IsDropSet,
    bool IsMyoRep,
    bool IsCluster,
    decimal ExpectedRPE,
    List<string> AimMuscleGroups,
    bool IsRestPause = false
);