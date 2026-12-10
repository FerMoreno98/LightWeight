using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.DeleteProgressPhoto;

public sealed class DeleteProgressPhotoCommandValidator : AbstractValidator<DeleteProgressPhotoCommand>
{
    public DeleteProgressPhotoCommandValidator()
    {
        RuleFor(x => x.PhotoId).NotEmpty();
        RuleFor(x => x.UserId).NotEmpty();
    }
}
