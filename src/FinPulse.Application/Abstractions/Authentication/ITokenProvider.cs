using FinPulse.Domain.Entities;

namespace FinPulse.Application.Abstractions.Authentication;

// Handlers ask for a token without knowing it is a JWT or how it is signed.
public interface ITokenProvider
{
    AccessToken CreateAccessToken(User user);
}

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);
