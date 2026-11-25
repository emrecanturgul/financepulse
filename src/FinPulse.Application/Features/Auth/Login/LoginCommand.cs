using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Auth.Login;

// A command, not a query: login stores a new session and may upgrade the password hash.
public sealed record LoginCommand(string Email, string Password) : ICommand<AuthResult>;
