using FluentValidation;
using LightWeight.Auth.Domain.Aggregates;

namespace LightWeight.Auth.Application.Commands.PersonalAccessTokens.CreatePersonalAccessToken;

public sealed class CreatePersonalAccessTokenCommandValidator : AbstractValidator<CreatePersonalAccessTokenCommand>
{
    public CreatePersonalAccessTokenCommandValidator()
    {
        RuleFor(x => x.UserId)
            .NotEmpty();

        RuleFor(x => x.Name)
            .NotEmpty()
            .Must(n => !string.IsNullOrWhiteSpace(n))
            .WithMessage("Token name is required")
            .Must(n => n is null || n.Trim().Length <= PersonalAccessToken.MaxNameLength)
            .WithMessage($"Token name must be at most {PersonalAccessToken.MaxNameLength} characters");
    }
}
