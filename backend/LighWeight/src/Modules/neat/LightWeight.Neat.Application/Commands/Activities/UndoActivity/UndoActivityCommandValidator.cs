using FluentValidation;

namespace LightWeight.Neat.Application.Commands.Activities.UndoActivity;

public sealed class UndoActivityCommandValidator : AbstractValidator<UndoActivityCommand>
{
    public UndoActivityCommandValidator()
    {
        RuleFor(x => x.TemplateId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
