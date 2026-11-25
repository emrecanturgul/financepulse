namespace FinPulse.Application.Abstractions.Authentication;

// Per-account brute-force protection. Keyed by the normalized email, so it holds even when the attacker
// changes IP addresses (the per-IP rate limiter in the Api is the second layer).
public interface ILoginThrottle
{
    // True while the account is locked; retryAfter says how long is left.
    bool IsLockedOut(string accountKey, out TimeSpan retryAfter);

    void RegisterFailure(string accountKey);

    // A successful login clears the history, so honest typos do not add up over days.
    void Reset(string accountKey);
}
