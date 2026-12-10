using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.UploadProgressPhoto;

public sealed class UploadProgressPhotoCommandValidator : AbstractValidator<UploadProgressPhotoCommand>
{
    public UploadProgressPhotoCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.TakenAt).NotEmpty();
        RuleFor(x => x.Pose).IsInEnum();
        RuleFor(x => x.Thumb).NotNull();
        RuleFor(x => x.ThumbSize).GreaterThan(0);
        RuleFor(x => x.View).NotNull();
        RuleFor(x => x.ViewSize).GreaterThan(0);
    }
}
