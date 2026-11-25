using FluentValidation;

namespace FinPulse.Application.Features.Auth.Register;

internal sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        // Maximum lengths match the database columns, so a valid request can always be saved.
        RuleFor(x => x.CompanyName).NotEmpty().MaximumLength(200).WithName("Şirket adı");
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200).WithName("Ad soyad");
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254).WithName("E-posta");

        // Length over composition rules (NIST SP 800-63B). The upper limit stops CPU exhaustion via huge inputs to PBKDF2.
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128).WithName("Parola");
    }
}
