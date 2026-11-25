using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Auth.GetCurrentUser;

// UserId comes from the validated token, never from the request body.
public sealed record GetCurrentUserQuery(Guid UserId) : IQuery<CurrentUserResponse>;

public sealed record CurrentUserResponse(
    Guid Id,
    string Email,
    string FullName,
    UserRole Role,
    Guid CompanyId,
    string CompanyName);
