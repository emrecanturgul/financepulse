using FinPulse.Domain.Enums;

namespace FinPulse.Application.Abstractions.Authentication;

// The signed-in user, read from the validated token. Handlers use this instead of ids sent by the client,
// so a request can never act on another company's data by changing a field.
public interface ICurrentUser
{
    Guid UserId { get; }
    Guid CompanyId { get; }
    UserRole Role { get; }
}
