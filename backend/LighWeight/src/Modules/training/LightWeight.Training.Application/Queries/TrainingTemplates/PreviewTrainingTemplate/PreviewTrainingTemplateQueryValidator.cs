using FluentValidation;
using LightWeight.Training.Application.TemplatePlans;

namespace LightWeight.Training.Application.Queries.TrainingTemplates.PreviewTrainingTemplate;

/// <summary>Called by the handler: the mediator only validates commands</summary>
public sealed class PreviewTrainingTemplateQueryValidator : AbstractValidator<PreviewTrainingTemplateQuery>
{
    public PreviewTrainingTemplateQueryValidator()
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
