using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Auth.Register;

// Signing up creates the company and its first user (Manager) together; other users are added later by a manager.
public sealed record RegisterCommand(string CompanyName, string FullName, string Email, string Password)
    : ICommand<AuthResponse>;
