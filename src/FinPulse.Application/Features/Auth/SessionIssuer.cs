using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Domain.Entities;

namespace FinPulse.Application.Features.Auth;

// Register, login and refresh all end the same way; one place keeps the three from drifting apart.
internal sealed class SessionIssuer(IAppDbContext db, ITokenProvider tokenProvider)
{
    // Adds the refresh token to the context but does not save, so the caller commits it with its own changes.
    public AuthResult Issue(User user)
    {
        var accessToken = tokenProvider.CreateAccessToken(user);
        var refreshToken = tokenProvider.CreateRefreshToken();

        db.RefreshTokens.Add(new RefreshToken(user.Id, refreshToken.TokenHash, refreshToken.ExpiresAt));

        return new AuthResult(accessToken.Token, accessToken.ExpiresAt, refreshToken.Token, refreshToken.ExpiresAt);
    }
}
