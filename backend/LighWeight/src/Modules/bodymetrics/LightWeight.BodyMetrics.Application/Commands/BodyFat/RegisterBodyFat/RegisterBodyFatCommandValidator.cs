using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.RegisterBodyFat;

public sealed class RegisterBodyFatCommandValidator : AbstractValidator<RegisterBodyFatCommand>
{
    public RegisterBodyFatCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.MeasuredAt)
            .NotEmpty();
    }
}
