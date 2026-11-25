using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Auth.RefreshSession;

// Exchanges a refresh token for a new access token and a new refresh token (rotation: each refresh token works once).
public sealed record RefreshSessionCommand(string RefreshToken) : ICommand<AuthResult>;
