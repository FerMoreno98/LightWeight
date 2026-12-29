using FluentValidation;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Training.Application.Commands.TrainingTemplates.UpdateFullTrainingTemplate;

public sealed class UpdateFullTrainingTemplateCommandValidator : AbstractValidator<UpdateFullTrainingTemplateCommand>
{
    public UpdateFullTrainingTemplateCommandValidator()
    {
        RuleFor(x => x.TrainingTemplateId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Changes)
            .NotNull()
            .SetValidator(new TemplateChangesValidator());
    }
}
