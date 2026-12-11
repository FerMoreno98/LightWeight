using FluentValidation;

namespace LightWeight.Training.Application.Commands.TrainingSessions.ChangeTrainingSessionLocation;

public sealed class ChangeTrainingSessionLocationCommandValidator : AbstractValidator<ChangeTrainingSessionLocationCommand>
{
    public ChangeTrainingSessionLocationCommandValidator()
    {
        RuleFor(x => x.TrainingSessionId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
