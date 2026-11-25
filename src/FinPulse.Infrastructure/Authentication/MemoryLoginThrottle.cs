using FinPulse.Application.Abstractions.Authentication;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace FinPulse.Infrastructure.Authentication;

public sealed class LoginThrottleOptions
{
    public const string SectionName = "Security:LoginThrottle";

    public int MaxFailures { get; init; } = 5;
    public int WindowMinutes { get; init; } = 15;
}

// In-memory is enough for one API instance; with several instances this moves to Redis.
// IMemoryCache (not a plain dictionary) so entries for random emails an attacker invents expire instead of piling up.
internal sealed class MemoryLoginThrottle(
    IMemoryCache cache,
    IOptions<LoginThrottleOptions> options,
    TimeProvider timeProvider,
    ILogger<MemoryLoginThrottle> logger) : ILoginThrottle
{
    private readonly TimeSpan _window = TimeSpan.FromMinutes(options.Value.WindowMinutes);

    public bool IsLockedOut(string accountKey, out TimeSpan retryAfter)
    {
        retryAfter = TimeSpan.Zero;
        if (!cache.TryGetValue(Key(accountKey), out FailureState? state) || state is null)
            return false;

        lock (state)
        {
            var now = timeProvider.GetUtcNow();
            if (state.LockedUntil is { } until && until > now)
            {
                retryAfter = until - now;
                return true;
            }
            return false;
        }
    }

    public void RegisterFailure(string accountKey)
    {
        var state = cache.GetOrCreate(Key(accountKey), entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = _window * 2;
            return new FailureState(timeProvider.GetUtcNow());
        })!;

        lock (state)
        {
            var now = timeProvider.GetUtcNow();
            // Failures older than the window no longer count.
            if (now - state.WindowStart > _window)
            {
                state.WindowStart = now;
                state.Count = 0;
            }

            state.Count++;
            if (state.Count >= options.Value.MaxFailures && state.LockedUntil is null)
            {
                state.LockedUntil = now + _window;
                // No email in the log (personal data); the warning itself makes brute force visible.
                logger.LogWarning("Login locked for {Minutes} minutes after {Failures} failed attempts",
                    options.Value.WindowMinutes, state.Count);
            }
        }
    }

    public void Reset(string accountKey) => cache.Remove(Key(accountKey));

    private static string Key(string accountKey) => $"login-failures:{accountKey}";

    private sealed class FailureState(DateTimeOffset windowStart)
    {
        public DateTimeOffset WindowStart { get; set; } = windowStart;
        public int Count { get; set; }
        public DateTimeOffset? LockedUntil { get; set; }
    }
}
