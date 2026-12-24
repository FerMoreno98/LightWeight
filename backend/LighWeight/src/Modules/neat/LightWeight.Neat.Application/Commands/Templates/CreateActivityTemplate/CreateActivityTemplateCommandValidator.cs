using FluentValidation;

namespace LightWeight.Neat.Application.Commands.Templates.CreateActivityTemplate;

public sealed class CreateActivityTemplateCommandValidator : AbstractValidator<CreateActivityTemplateCommand>
{
    public CreateActivityTemplateCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(300);
    }
}
