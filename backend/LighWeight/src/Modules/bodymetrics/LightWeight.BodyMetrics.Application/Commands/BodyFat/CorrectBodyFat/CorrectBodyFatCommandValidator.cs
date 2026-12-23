using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.CorrectBodyFat;

public sealed class CorrectBodyFatCommandValidator : AbstractValidator<CorrectBodyFatCommand>
{
    public CorrectBodyFatCommandValidator()
    {
        RuleFor(x => x.MeasurementId)
            .NotEmpty();

        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.MeasuredAt)
            .NotEmpty();
    }
}
