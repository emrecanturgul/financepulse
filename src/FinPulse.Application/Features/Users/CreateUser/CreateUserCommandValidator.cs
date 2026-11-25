using FluentValidation;

namespace FinPulse.Application.Features.Users.CreateUser;

internal sealed class CreateUserCommandValidator : AbstractValidator<CreateUserCommand>
{
    public CreateUserCommandValidator()
    {
        // Same limits as registration, so every account follows one password rule.
        RuleFor(x => x.FullName).NotEmpty().MaximumLength(200).WithName("Ad soyad");
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(254).WithName("E-posta");
        RuleFor(x => x.Password).NotEmpty().MinimumLength(8).MaximumLength(128).WithName("Parola");
        RuleFor(x => x.Role).IsInEnum().WithName("Rol");
    }
}
