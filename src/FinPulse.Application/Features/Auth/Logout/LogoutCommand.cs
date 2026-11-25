using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Auth.Logout;

// Ends one session. The access token cannot be revoked; it simply expires within minutes.
public sealed record LogoutCommand(string RefreshToken) : ICommand<bool>;
