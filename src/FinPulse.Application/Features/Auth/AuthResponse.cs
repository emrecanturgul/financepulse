namespace FinPulse.Application.Features.Auth;

// Shared by register and login; the refresh token joins it in task 32.
public sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);
