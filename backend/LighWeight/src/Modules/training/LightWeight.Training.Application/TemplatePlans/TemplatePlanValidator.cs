using FluentValidation;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;

namespace LightWeight.Training.Application.TemplatePlans;

/// <summary>
/// Rules of a plan that do not need the database. The maximums are not training advice:
/// they only stop an absurd plan from being stored
/// </summary>
public sealed class TemplatePlanValidator : AbstractValidator<TemplatePlan>
{
    public const int MaxDurationInDays = 31;
    public const int MaxSessions = 14;
    public const int MaxSets = 300;

    public TemplatePlanValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(TrainingTemplate.NameMaxLength);

        RuleFor(x => x.VolumeLandmark)
            .NotEmpty()
            .IsEnumName(typeof(VolumeLandmarks), caseSensitive: false);

        RuleFor(x => x.TrainingDistribution)
            .NotEmpty()
            .IsEnumName(typeof(TrainingDistribution), caseSensitive: false);

        RuleFor(x => x.DurationInDays)
            .InclusiveBetween(1, MaxDurationInDays);

        RuleFor(x => x.Sessions)
            .NotEmpty()
            .Must(sessions => sessions is null || sessions.Count <= MaxSessions)
            .WithMessage($"A template can't have more than {MaxSessions} sessions")
            .Must(sessions => sessions is null || CountSets(sessions) <= MaxSets)
            .WithMessage($"A template can't have more than {MaxSets} sets");

        RuleForEach(x => x.Sessions)
            .NotNull()
            .SetValidator(new TemplatePlanSessionValidator());
    }

    private static long CountSets(List<TemplatePlanSession> sessions)
        => sessions.Sum(s => s?.Exercises?.Sum(e => (long)(e?.Series ?? 0)) ?? 0);
}

public sealed class TemplatePlanSessionValidator : AbstractValidator<TemplatePlanSession>
{
    public const int NameMaxLength = 100;
    public const int MaxExercises = 20;

    public TemplatePlanSessionValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(NameMaxLength);

        RuleFor(x => x.Exercises)
            .NotEmpty()
            .Must(exercises => exercises is null || exercises.Count <= MaxExercises)
            .WithMessage($"A session can't have more than {MaxExercises} exercises")
            .Must(HaveTwoExercisesPerSuperSet)
            .WithMessage("Every superset needs at least two different exercises of the same session");

        RuleForEach(x => x.Exercises)
            .NotNull()
            .SetValidator(new TemplatePlanExerciseValidator());
    }

    private static bool HaveTwoExercisesPerSuperSet(List<TemplatePlanExercise>? exercises)
        => exercises is null || exercises
            .Where(e => e?.SuperSetLabel is not null)
            .GroupBy(e => e.SuperSetLabel, StringComparer.OrdinalIgnoreCase)
            .All(g => g.Select(e => e.ExerciseId).Distinct().Count() >= 2);
}

public sealed class TemplatePlanExerciseValidator : AbstractValidator<TemplatePlanExercise>
{
    public const int MaxSeries = 20;
    public const int MaxReps = 100;

    public TemplatePlanExerciseValidator()
    {
        RuleFor(x => x.ExerciseId)
            .NotEmpty();

        RuleFor(x => x.Series)
            .InclusiveBetween(1, MaxSeries);

        RuleFor(x => x.MinReps)
            .GreaterThan(0);

        RuleFor(x => x.MaxReps)
            .LessThanOrEqualTo(MaxReps)
            .GreaterThanOrEqualTo(x => x.MinReps);

        RuleFor(x => x.ExpectedRPE)
            .InclusiveBetween(1, 10);

        RuleFor(x => x.Technique)
            .IsEnumName(typeof(TemplatePlanTechnique), caseSensitive: false)
            .When(x => x.Technique is not null);

        RuleForEach(x => x.AimMuscleGroups)
            .NotNull()
            .IsEnumName(typeof(MuscleGroups), caseSensitive: false);
    }
}
