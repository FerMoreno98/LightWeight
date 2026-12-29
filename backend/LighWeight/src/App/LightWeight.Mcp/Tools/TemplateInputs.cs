using System.ComponentModel;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Mcp.Tools;

internal static class OptionalInput
{
    /// <summary>The AI often sends "" instead of leaving out an optional value. Any other wrong value is kept, so it is rejected</summary>
    public static string? Normalize(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

/// <summary>What the AI sends to preview or create a template. The descriptions are part of the schema of the tools</summary>
public sealed record TemplateInput
{
    [Description("Name of the template, e.g. 'Semana MAV'. Max 200 characters.")]
    public required string Name { get; init; }

    [Description("General intent of the template: MV, MEV, MAV or MRV. It is only a label: what matters is the volume of each muscle.")]
    public required string VolumeLandmark { get; init; }

    [Description("PushPullLegs, UpperLower, Weider, Phat, FullBody or Other.")]
    public required string TrainingDistribution { get; init; }

    [Description("Days the template takes to complete, usually 7 (1..31).")]
    public required int DurationInDays { get; init; }

    [Description("Every session of the template, in order (1..14).")]
    public required List<TemplateSessionInput> Sessions { get; init; }

    internal TemplatePlan ToPlan() => new
    (
        Name,
        VolumeLandmark,
        TrainingDistribution,
        DurationInDays,
        Sessions?.Select(s => s?.ToPlan()!).ToList()!
    );
}

public sealed record TemplateSessionInput
{
    [Description("Name of the session, e.g. 'Push A'. Max 100 characters.")]
    public required string Name { get; init; }

    [Description("Exercises in the order they are performed (1..20).")]
    public required List<TemplateExerciseInput> Exercises { get; init; }

    internal TemplatePlanSession ToPlan() => new(Name, Exercises?.Select(e => e?.ToPlan()!).ToList()!);
}

public sealed record TemplateExerciseInput
{
    [Description("Exercise ID (GUID) from search_exercises or get_template_detail. Never invent it.")]
    public required Guid ExerciseId { get; init; }

    [Description("Number of identical sets (1..20). If some sets differ (e.g. a top set and back-off sets), send the exercise in several entries.")]
    public required int Series { get; init; }

    [Description("Lower end of the repetition range.")]
    public required int MinReps { get; init; }

    [Description("Upper end of the repetition range (max 100).")]
    public required int MaxReps { get; init; }

    [Description("Target RPE, 1 to 10 (10 = failure, 8 = 2 reps in reserve).")]
    public required decimal ExpectedRpe { get; init; }

    [Description("Muscle groups these sets count for, among the primary and secondary ones of the exercise. Omit it to count only the primary ones. " +
        "When copying sets from an existing template, keep its aimMuscleGroups.")]
    public List<string>? AimMuscleGroups { get; init; }

    [Description("DropSet, Cluster, MyoRep or RestPause. Omit it for normal sets.")]
    public string? Technique { get; init; }

    [Description("Any label, e.g. 'A'. Entries of the same session that share it form a superset, which needs at least two different exercises.")]
    public string? SuperSet { get; init; }

    internal TemplatePlanExercise ToPlan()
        => new(ExerciseId, Series, MinReps, MaxReps, ExpectedRpe, AimMuscleGroups, OptionalInput.Normalize(Technique), SuperSet);
}
