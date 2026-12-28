using FluentValidation;
using LightWeight.Training.Domain.Enum;

namespace LightWeight.Training.Application.Queries.Exercises.SearchExercises;

/// <summary>Called by the handler: the mediator only validates commands</summary>
public sealed class SearchExercisesQueryValidator : AbstractValidator<SearchExercisesQuery>
{
    public const int MaxLimit = 100;

    public SearchExercisesQueryValidator()
    {
        RuleFor(x => x.MuscleGroup)
            .IsEnumName(typeof(MuscleGroups), caseSensitive: false)
            .When(x => x.MuscleGroup is not null);

        RuleFor(x => x.Limit)
            .InclusiveBetween(1, MaxLimit);
    }
}
