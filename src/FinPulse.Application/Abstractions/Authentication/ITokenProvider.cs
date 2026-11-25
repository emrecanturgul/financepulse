using FinPulse.Domain.Entities;

namespace FinPulse.Application.Abstractions.Authentication;

// Handlers ask for tokens without knowing they are a JWT and a random string, or how they are signed and hashed.
public interface ITokenProvider
{
    AccessToken CreateAccessToken(User user);

    NewRefreshToken CreateRefreshToken();

    // Lookups use the hash because only the hash is stored.
    string HashRefreshToken(string refreshToken);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

// Token goes to the client once and is never stored; TokenHash is what the database keeps.
public sealed record NewRefreshToken(string Token, string TokenHash, DateTimeOffset ExpiresAt);
