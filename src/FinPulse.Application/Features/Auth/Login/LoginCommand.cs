using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Auth.Login;

// A command, not a query: a successful login may upgrade the stored password hash.
public sealed record LoginCommand(string Email, string Password) : ICommand<AuthResponse>;
