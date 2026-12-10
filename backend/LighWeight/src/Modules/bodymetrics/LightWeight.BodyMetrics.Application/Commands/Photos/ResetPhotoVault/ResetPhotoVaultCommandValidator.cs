using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.ResetPhotoVault;

public sealed class ResetPhotoVaultCommandValidator : AbstractValidator<ResetPhotoVaultCommand>
{
    public ResetPhotoVaultCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
    }
}
