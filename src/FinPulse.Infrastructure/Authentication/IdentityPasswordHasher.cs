using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Domain.Entities;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
// Both namespaces define PasswordVerificationResult; aliases make every use explicit.
using IdentityResult = Microsoft.AspNetCore.Identity.PasswordVerificationResult;
using PasswordVerificationResult = FinPulse.Application.Abstractions.Authentication.PasswordVerificationResult;

namespace FinPulse.Infrastructure.Authentication;

// Wraps ASP.NET Core Identity's hasher (PBKDF2-HMAC-SHA512, random salt, versioned format) without the rest of Identity.
internal sealed class IdentityPasswordHasher : IPasswordHasher
{
    // OWASP Password Storage Cheat Sheet value for PBKDF2-HMAC-SHA512; Identity's default (100,000) is below it.
    // Raising it later is safe: older hashes verify as SuccessRehashNeeded and get upgraded on login.
    private const int IterationCount = 220_000;

    private readonly PasswordHasher<User> _inner = new(Options.Create(new PasswordHasherOptions
    {
        CompatibilityMode = PasswordHasherCompatibilityMode.IdentityV3,
        IterationCount = IterationCount,
    }));

    public string Hash(string password)
    {
        // An empty password reaching here means a missing validator, so fail loudly instead of storing it.
        ArgumentException.ThrowIfNullOrEmpty(password);

        // The default implementation ignores the user argument.
        return _inner.HashPassword(null!, password);
    }

    public PasswordVerificationResult Verify(string passwordHash, string providedPassword)
    {
        ArgumentException.ThrowIfNullOrEmpty(passwordHash);

        if (string.IsNullOrEmpty(providedPassword))
            return PasswordVerificationResult.Failed;

        return _inner.VerifyHashedPassword(null!, passwordHash, providedPassword) switch
        {
            IdentityResult.Success => PasswordVerificationResult.Success,
            IdentityResult.SuccessRehashNeeded => PasswordVerificationResult.SuccessRehashNeeded,
            _ => PasswordVerificationResult.Failed,
        };
    }
}
