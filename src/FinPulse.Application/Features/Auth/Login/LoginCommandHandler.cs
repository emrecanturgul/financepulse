using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Auth.Login;

internal sealed class LoginCommandHandler(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    SessionIssuer sessionIssuer,
    ILoginThrottle loginThrottle) : IRequestHandler<LoginCommand, AuthResult>
{
    // Same message for unknown email and wrong password, so the response does not reveal who has an account.
    private const string InvalidCredentials = "E-posta veya parola hatalı.";
    private const string TooManyAttempts = "Çok fazla başarısız giriş denemesi. Lütfen bir süre sonra tekrar deneyin.";

    // Verified against when the email is unknown, so both failures take the same ~90 ms and timing reveals nothing.
    private static string? _dummyHash;

    public async Task<AuthResult> Handle(LoginCommand request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);

        // Checked before any password work: a locked account gives the attacker neither answers nor our CPU time.
        // Unknown emails are throttled the same way, so a lockout does not reveal whether the account exists.
        if (loginThrottle.IsLockedOut(email, out var retryAfter))
            throw new TooManyRequestsException(TooManyAttempts, retryAfter);

        var user = await db.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);

        if (user is null)
        {
            _dummyHash ??= passwordHasher.Hash("timing-equalizer");
            passwordHasher.Verify(_dummyHash, request.Password);
            loginThrottle.RegisterFailure(email);
            throw new UnauthorizedException(InvalidCredentials);
        }

        var result = passwordHasher.Verify(user.PasswordHash, request.Password);
        if (result == PasswordVerificationResult.Failed)
        {
            loginThrottle.RegisterFailure(email);
            throw new UnauthorizedException(InvalidCredentials);
        }

        loginThrottle.Reset(email);

        // The password is only available in plain text right now, so this is the one chance to re-hash with current settings.
        if (result == PasswordVerificationResult.SuccessRehashNeeded)
            user.ChangePasswordHash(passwordHasher.Hash(request.Password));

        var session = sessionIssuer.Issue(user);

        // Saves the new session and, if needed, the upgraded hash in one transaction.
        await db.SaveChangesAsync(cancellationToken);

        return session;
    }
}
