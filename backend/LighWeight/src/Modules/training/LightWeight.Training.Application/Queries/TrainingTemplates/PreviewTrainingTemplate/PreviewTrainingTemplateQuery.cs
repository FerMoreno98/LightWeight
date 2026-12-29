using LightWeight.shared.Mediator;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Training.Application.Queries.TrainingTemplates.PreviewTrainingTemplate;

/// <summary>
/// Checks a plan exactly as creating it would and returns its volume, without saving anything
/// </summary>
/// <param name="BaseTrainingTemplateId">Template of the user (of any of their programs) to compare the volume with</param>
public sealed record PreviewTrainingTemplateQuery
(
    Guid ProgramId,
    Guid UserId,
    TemplatePlan Plan,
    Guid? BaseTrainingTemplateId = null
) : IQuery<PreviewTrainingTemplateResponse>;

/// <param name="Volume">Sets in the whole template (DurationInDays, not necessarily a week) per muscle group</param>
public sealed record PreviewTrainingTemplateResponse
(
    string ProgramName,
    string Name,
    string VolumeLandmark,
    string TrainingDistribution,
    int DurationInDays,
    int TotalSets,
    IReadOnlyList<PreviewSessionResponse> Sessions,
    IReadOnlyList<PreviewMuscleVolumeResponse> Volume,
    PreviewBaseTemplateResponse? BaseTemplate
);

public sealed record PreviewSessionResponse(string Name, int SetsCount, IReadOnlyList<PreviewExerciseResponse> Exercises);

public sealed record PreviewExerciseResponse(Guid ExerciseId, string ExerciseName, int SetsCount);

/// <param name="DirectSets">Sets of exercises that have the group as a primary one</param>
/// <param name="IndirectSets">Sets aimed at the group with exercises that only work it as a secondary one</param>
/// <param name="DirectSetsPerWeek">Direct sets in 7 days: the ones to compare with volume landmarks and with a template of another length</param>
/// <param name="Zone">VolumeZone of the weekly direct sets, for a group that is not prioritized (null without published landmarks)</param>
/// <param name="BaseDirectSets">Same count in the base template (null without base)</param>
/// <param name="BaseIndirectSets">Same count in the base template (null without base)</param>
/// <param name="BaseDirectSetsPerWeek">Same count in the base template (null without base)</param>
/// <param name="BaseZone">Zone of the group in the base template</param>
public sealed record PreviewMuscleVolumeResponse
(
    string MuscleGroup,
    int DirectSets,
    int IndirectSets,
    decimal DirectSetsPerWeek,
    string? Zone,
    int? BaseDirectSets,
    int? BaseIndirectSets,
    decimal? BaseDirectSetsPerWeek,
    string? BaseZone
)
{
    public int? DirectSetsDifference => DirectSets - BaseDirectSets;
    public decimal? DirectSetsPerWeekDifference => DirectSetsPerWeek - BaseDirectSetsPerWeek;
    public int? IndirectSetsDifference => IndirectSets - BaseIndirectSets;
}

public sealed record PreviewBaseTemplateResponse(Guid Id, string Name, string VolumeLandmark, int DurationInDays, int TotalSets);
