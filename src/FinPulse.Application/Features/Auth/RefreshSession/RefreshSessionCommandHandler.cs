using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinPulse.Application.Features.Auth.RefreshSession;

internal sealed class RefreshSessionCommandHandler(
    IAppDbContext db,
    ITokenProvider tokenProvider,
    SessionIssuer sessionIssuer,
    TimeProvider timeProvider,
    ILogger<RefreshSessionCommandHandler> logger) : IRequestHandler<RefreshSessionCommand, AuthResult>
{
    // One message for missing, unknown, expired and reused tokens: the client's answer is the same (log in again).
    private const string SessionInvalid = "Oturum geçersiz. Lütfen yeniden giriş yapın.";

    public async Task<AuthResult> Handle(RefreshSessionCommand request, CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(request.RefreshToken))
            throw new UnauthorizedException(SessionInvalid);

        var tokenHash = tokenProvider.HashRefreshToken(request.RefreshToken);
        var stored = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == tokenHash, cancellationToken)
            ?? throw new UnauthorizedException(SessionInvalid);

        var now = timeProvider.GetUtcNow();

        // A revoked token coming back means two parties hold it, so one of them stole it. We cannot tell which,
        // so every session of this user ends (OAuth 2.0 Security BCP, refresh token reuse detection).
        if (stored.RevokedAt is not null)
        {
            var activeTokens = await db.RefreshTokens
                .Where(t => t.UserId == stored.UserId && t.RevokedAt == null)
                .ToListAsync(cancellationToken);
            foreach (var token in activeTokens)
                token.Revoke(now);
            await db.SaveChangesAsync(cancellationToken);

            logger.LogWarning("Refresh token reuse detected for user {UserId}; {SessionCount} active session(s) revoked",
                stored.UserId, activeTokens.Count);
            throw new UnauthorizedException(SessionInvalid);
        }

        if (!stored.IsActive(now))
            throw new UnauthorizedException(SessionInvalid);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Id == stored.UserId, cancellationToken)
            ?? throw new UnauthorizedException(SessionInvalid);

        // Atomic check-and-revoke in one UPDATE: if two requests race with the same token, only one row update wins.
        var revoked = await db.RefreshTokens
            .Where(t => t.Id == stored.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(setters => setters.SetProperty(t => t.RevokedAt, now), cancellationToken);
        if (revoked == 0)
            throw new UnauthorizedException(SessionInvalid);

        var session = sessionIssuer.Issue(user);
        await db.SaveChangesAsync(cancellationToken);

        return session;
    }
}
