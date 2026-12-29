using FluentValidation;
using LightWeight.Training.Domain.Entities;
using LightWeight.Training.Domain.Enum;

namespace LightWeight.Training.Application.TemplatePlans;

/// <summary>Rules of the changes that do not need the template. What is added follows the same rules as a new plan</summary>
public sealed class TemplateChangesValidator : AbstractValidator<TemplateChanges>
{
    public TemplateChangesValidator()
    {
        RuleFor(x => x)
            .Must(HaveSomething)
            .WithMessage("There is nothing to change");

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(TrainingTemplate.NameMaxLength)
            .When(x => x.Name is not null);

        RuleFor(x => x.VolumeLandmark)
            .IsEnumName(typeof(VolumeLandmarks), caseSensitive: false)
            .When(x => x.VolumeLandmark is not null);

        RuleForEach(x => x.UpdateSets)
            .NotNull()
            .SetValidator(new TemplateSetChangeValidator());

        RuleForEach(x => x.AddExercises)
            .NotNull()
            .ChildRules(addition => addition.RuleFor(a => a.Exercise)
                .NotNull()
                .SetValidator(new TemplatePlanExerciseValidator()));

        RuleForEach(x => x.ReorderSets)
            .NotNull()
            .ChildRules(order => order.RuleFor(o => o.TemplateSetIds).NotEmpty());

        RuleForEach(x => x.CreateSuperSets)
            .NotEmpty();

        RuleForEach(x => x.RenameSessions)
            .NotNull()
            .ChildRules(rename => rename.RuleFor(r => r.Name)
                .NotEmpty()
                .MaximumLength(TemplatePlanSessionValidator.NameMaxLength));

        RuleForEach(x => x.AddSessions)
            .NotNull()
            .SetValidator(new TemplatePlanSessionValidator());
    }

    private static bool HaveSomething(TemplateChanges changes)
        => changes.Name is not null
            || changes.VolumeLandmark is not null
            || changes.RemoveSetIds?.Count > 0
            || changes.UpdateSets?.Count > 0
            || changes.AddExercises?.Count > 0
            || changes.ReorderSets?.Count > 0
            || changes.CreateSuperSets?.Count > 0
            || changes.RemoveSuperSetIds?.Count > 0
            || changes.RemoveSessionIds?.Count > 0
            || changes.RenameSessions?.Count > 0
            || changes.AddSessions?.Count > 0
            || changes.ReorderSessions?.Count > 0;
}

public sealed class TemplateSetChangeValidator : AbstractValidator<TemplateSetChange>
{
    public TemplateSetChangeValidator()
    {
        RuleFor(x => x.SetIds)
            .NotEmpty();

        RuleFor(x => x)
            .Must(x => x.MinReps is not null || x.MaxReps is not null || x.ExpectedRPE is not null
                || x.AimMuscleGroups is not null || x.Technique is not null)
            .WithMessage("The change of these sets has no field to change");

        // A range with its limits swapped is silently fixed by RepetitionRange, so a single one could end up as the other limit
        RuleFor(x => x)
            .Must(x => x.MinReps is null == x.MaxReps is null)
            .WithMessage("MinReps and MaxReps must be sent together");

        RuleFor(x => x.MinReps)
            .GreaterThan(0);

        RuleFor(x => x.MaxReps)
            .LessThanOrEqualTo(TemplatePlanExerciseValidator.MaxReps)
            .GreaterThanOrEqualTo(x => x.MinReps);

        RuleFor(x => x.ExpectedRPE)
            .InclusiveBetween(1, 10);

        RuleFor(x => x.AimMuscleGroups)
            .NotEmpty()
            .When(x => x.AimMuscleGroups is not null);

        RuleForEach(x => x.AimMuscleGroups)
            .NotNull()
            .IsEnumName(typeof(MuscleGroups), caseSensitive: false);

        RuleFor(x => x.Technique)
            .IsEnumName(typeof(TemplatePlanTechnique), caseSensitive: false)
            .When(x => x.Technique is not null && !x.Technique.Equals(TemplateSetChange.NoTechnique, StringComparison.OrdinalIgnoreCase));
    }
}
