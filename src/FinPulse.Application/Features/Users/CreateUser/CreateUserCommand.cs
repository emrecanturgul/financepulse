using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Users.CreateUser;

// No CompanyId here: the new user always joins the manager's own company (taken from the token).
public sealed record CreateUserCommand(string FullName, string Email, string Password, UserRole Role)
    : ICommand<CreatedUserResponse>;

public sealed record CreatedUserResponse(Guid Id);
