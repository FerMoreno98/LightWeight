using FluentValidation;

namespace LightWeight.Neat.Application.Commands.Activities.LogActivity;

public sealed class LogActivityCommandValidator : AbstractValidator<LogActivityCommand>
{
    public LogActivityCommandValidator()
    {
        RuleFor(x => x.TemplateId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
