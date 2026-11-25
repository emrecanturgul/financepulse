namespace FinPulse.Application.Abstractions.Authentication;

// Use cases depend on this, not on a hashing library, so the algorithm can change without touching them.
public interface IPasswordHasher
{
    string Hash(string password);

    PasswordVerificationResult Verify(string passwordHash, string providedPassword);
}

// Starts at 1 like the domain enums: 0 would mean a forgotten value, not a real result.
public enum PasswordVerificationResult
{
    Failed = 1,
    Success = 2,

    // Correct password, but the stored hash uses weaker settings; the caller should store a fresh hash.
    SuccessRehashNeeded = 3,
}
