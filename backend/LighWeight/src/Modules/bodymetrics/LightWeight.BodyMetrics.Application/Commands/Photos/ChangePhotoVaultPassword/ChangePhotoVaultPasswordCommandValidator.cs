using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.ChangePhotoVaultPassword;

public sealed class ChangePhotoVaultPasswordCommandValidator : AbstractValidator<ChangePhotoVaultPasswordCommand>
{
    public ChangePhotoVaultPasswordCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Salt).NotEmpty();
        RuleFor(x => x.Iterations).GreaterThan(0);
        RuleFor(x => x.WrappedKey).NotEmpty();
    }
}
