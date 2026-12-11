using FluentValidation;

namespace LightWeight.Training.Application.Commands.TrainingLocations.DeleteTrainingLocation;

public sealed class DeleteTrainingLocationCommandValidator : AbstractValidator<DeleteTrainingLocationCommand>
{
    public DeleteTrainingLocationCommandValidator()
    {
        RuleFor(x => x.LocationId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
