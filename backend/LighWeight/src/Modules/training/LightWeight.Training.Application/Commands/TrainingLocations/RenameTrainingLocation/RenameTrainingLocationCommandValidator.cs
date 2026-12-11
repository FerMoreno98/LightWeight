using FluentValidation;

namespace LightWeight.Training.Application.Commands.TrainingLocations.RenameTrainingLocation;

public sealed class RenameTrainingLocationCommandValidator : AbstractValidator<RenameTrainingLocationCommand>
{
    public RenameTrainingLocationCommandValidator()
    {
        RuleFor(x => x.LocationId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);
    }
}
