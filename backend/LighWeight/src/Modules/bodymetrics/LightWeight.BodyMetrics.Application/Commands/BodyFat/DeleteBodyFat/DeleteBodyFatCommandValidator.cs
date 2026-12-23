using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.DeleteBodyFat;

public sealed class DeleteBodyFatCommandValidator : AbstractValidator<DeleteBodyFatCommand>
{
    public DeleteBodyFatCommandValidator()
    {
        RuleFor(x => x.MeasurementId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();
    }
}
