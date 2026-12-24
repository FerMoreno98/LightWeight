using FluentValidation;

namespace LightWeight.Neat.Application.Commands.Activities.CorrectActivity;

public sealed class CorrectActivityCommandValidator : AbstractValidator<CorrectActivityCommand>
{
    public CorrectActivityCommandValidator()
    {
        RuleFor(x => x.ActivityLogId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Date)
            .NotEmpty();
    }
}
