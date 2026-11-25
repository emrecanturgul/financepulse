using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Auth.Logout;

internal sealed class LogoutCommandHandler(
    IAppDbContext db,
    ITokenProvider tokenProvider,
    TimeProvider timeProvider) : IRequestHandler<LogoutCommand, bool>
{
    // Returns whether a session was ended; the endpoint answers 204 either way, so unknown tokens reveal nothing.
    public async Task<bool> Handle(LogoutCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
            return false;

        var tokenHash = tokenProvider.HashRefreshToken(request.RefreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken);
        if (stored is null || stored.RevokedAt is not null)
            return false;

        stored.Revoke(timeProvider.GetUtcNow());
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
