namespace FinPulse.Application.Features.Auth;

// Both tokens leave the use case; the Api decides how each travels (access token in the body, refresh token in a cookie).
public sealed record AuthResult(
    string AccessToken,
    DateTimeOffset AccessTokenExpiresAt,
    string RefreshToken,
    DateTimeOffset RefreshTokenExpiresAt);
