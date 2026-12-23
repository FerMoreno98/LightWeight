using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.BodyFat.EstimateBodyFatFromPhotos;

public sealed class EstimateBodyFatFromPhotosCommandValidator : AbstractValidator<EstimateBodyFatFromPhotosCommand>
{
    public EstimateBodyFatFromPhotosCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.CurrentPhotos)
            .NotNull()
            .Must(p => p.Count is >= 1 and <= 3)
            .WithMessage("Debes enviar entre 1 y 3 fotos del check-in actual");

        RuleFor(x => x.PreviousPhotos)
            .Must(p => p is null || p.Count <= 3)
            .WithMessage("Como máximo se pueden enviar 3 fotos del check-in anterior");
    }
}
