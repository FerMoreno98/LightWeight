using LightWeight.Training.Domain.Enum;

namespace LightWeight.Training.Api.DTOs;

public sealed record CreateTemplateSetRequest
(
    Guid ExerciseId,
    Guid TemplateSessionId,
    int Min,
    int Max,
    bool IsDropSet,
    bool IsMyoRep,
    bool IsCluster,
    decimal ExpectedRPE,
    int Series,
    List<string> AimMuscleGroups,
    bool IsRestPause = false
);
