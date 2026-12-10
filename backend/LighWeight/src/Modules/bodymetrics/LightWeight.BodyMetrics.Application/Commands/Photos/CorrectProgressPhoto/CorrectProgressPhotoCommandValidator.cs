using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.CorrectProgressPhoto;

public sealed class CorrectProgressPhotoCommandValidator : AbstractValidator<CorrectProgressPhotoCommand>
{
    public CorrectProgressPhotoCommandValidator()
    {
        RuleFor(x => x.PhotoId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.TakenAt).NotEmpty();
        RuleFor(x => x.Pose).IsInEnum();
    }
}
