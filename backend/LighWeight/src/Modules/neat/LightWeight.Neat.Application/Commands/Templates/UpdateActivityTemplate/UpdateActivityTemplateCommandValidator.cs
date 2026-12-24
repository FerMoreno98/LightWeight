using FluentValidation;

namespace LightWeight.Neat.Application.Commands.Templates.UpdateActivityTemplate;

public sealed class UpdateActivityTemplateCommandValidator : AbstractValidator<UpdateActivityTemplateCommand>
{
    public UpdateActivityTemplateCommandValidator()
    {
        RuleFor(x => x.TemplateId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .MaximumLength(100);

        RuleFor(x => x.Description)
            .MaximumLength(300);
    }
}
