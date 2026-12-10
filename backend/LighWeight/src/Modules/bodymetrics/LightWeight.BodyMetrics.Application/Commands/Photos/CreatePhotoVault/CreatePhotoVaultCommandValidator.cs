using FluentValidation;

namespace LightWeight.BodyMetrics.Application.Commands.Photos.CreatePhotoVault;

public sealed class CreatePhotoVaultCommandValidator : AbstractValidator<CreatePhotoVaultCommand>
{
    public CreatePhotoVaultCommandValidator()
    {
        RuleFor(x => x.UserId).NotEmpty();
        RuleFor(x => x.Salt).NotEmpty();
        RuleFor(x => x.Iterations).GreaterThan(0);
        RuleFor(x => x.WrappedKey).NotEmpty();
    }
}
