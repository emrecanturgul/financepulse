using FluentValidation;

namespace FinPulse.Application.Features.Auth.Login;

internal sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().MaximumLength(254).WithName("E-posta");

        // No minimum length here: a future stricter rule must not lock out users with older, shorter passwords.
        RuleFor(x => x.Password).NotEmpty().MaximumLength(128).WithName("Parola");
    }
}
