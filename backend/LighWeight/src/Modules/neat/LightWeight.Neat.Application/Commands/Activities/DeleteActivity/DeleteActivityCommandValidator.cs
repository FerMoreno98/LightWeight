using FluentValidation;

namespace LightWeight.Neat.Application.Commands.Activities.DeleteActivity;

public sealed class DeleteActivityCommandValidator : AbstractValidator<DeleteActivityCommand>
{
    public DeleteActivityCommandValidator()
    {
        RuleFor(x => x.ActivityLogId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
