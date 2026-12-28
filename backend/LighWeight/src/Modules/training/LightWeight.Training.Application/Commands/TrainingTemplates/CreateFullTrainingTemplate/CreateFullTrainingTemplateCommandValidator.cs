using FluentValidation;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.CreateFullTrainingTemplate;

public sealed class CreateFullTrainingTemplateCommandValidator : AbstractValidator<CreateFullTrainingTemplateCommand>
{
    public CreateFullTrainingTemplateCommandValidator()
    {
        RuleFor(x => x.ProgramId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Plan)
            .NotNull()
            .SetValidator(new TemplatePlanValidator());
    }
}
