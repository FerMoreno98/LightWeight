using FluentValidation;

namespace LightWeight.Training.Application.Commands.TrainingLocations.CreateTrainingLocation;

public sealed class CreateTrainingLocationCommandValidator : AbstractValidator<CreateTrainingLocationCommand>
{
    public CreateTrainingLocationCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);
    }
}
