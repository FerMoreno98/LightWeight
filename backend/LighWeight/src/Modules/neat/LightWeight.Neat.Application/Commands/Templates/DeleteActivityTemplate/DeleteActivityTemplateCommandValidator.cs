using FluentValidation;

namespace LightWeight.Neat.Application.Commands.Templates.DeleteActivityTemplate;

public sealed class DeleteActivityTemplateCommandValidator : AbstractValidator<DeleteActivityTemplateCommand>
{
    public DeleteActivityTemplateCommandValidator()
    {
        RuleFor(x => x.TemplateId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
