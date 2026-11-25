using System.Text.Json;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure.ExchangeRates;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Logging;

namespace FinPulse.Infrastructure.Caching;

// Redis is an optimisation, never a dependency: every failure is logged once and treated as a cache miss.
internal sealed class RedisCurrentRateCache(
    IDistributedCache cache,
    ExchangeRatesOptions options,
    TimeProvider timeProvider,
    ILogger<RedisCurrentRateCache> logger) : ICurrentRateCache
{
    // After a failure Redis is skipped for a while, so a downed server does not add a timeout to every request.
    private static readonly TimeSpan PauseAfterFailure = TimeSpan.FromSeconds(30);

    private long _pausedUntilTicks;

    public async Task<ExchangeRateResponse?> GetAsync(CurrencyCode currency, CancellationToken cancellationToken)
    {
        if (IsPaused())
            return null;

        try
        {
            var bytes = await cache.GetAsync(Key(currency), cancellationToken);
            return bytes is null ? null : JsonSerializer.Deserialize<ExchangeRateResponse>(bytes);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            Pause(exception);
            return null;
        }
    }

    public async Task SetAsync(ExchangeRateResponse rate, CancellationToken cancellationToken)
    {
        if (IsPaused())
            return;

        try
        {
            await cache.SetAsync(
                Key(rate.Currency),
                JsonSerializer.SerializeToUtf8Bytes(rate),
                new DistributedCacheEntryOptions { AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(options.CacheTtlMinutes) },
                cancellationToken);
        }
        catch (Exception exception) when (!cancellationToken.IsCancellationRequested)
        {
            Pause(exception);
        }
    }

    private static string Key(CurrencyCode currency) => $"rates:current:{currency}";

    private bool IsPaused() => timeProvider.GetUtcNow().UtcTicks < Interlocked.Read(ref _pausedUntilTicks);

    private void Pause(Exception exception)
    {
        Interlocked.Exchange(ref _pausedUntilTicks, (timeProvider.GetUtcNow() + PauseAfterFailure).UtcTicks);
        logger.LogWarning("Redis is unavailable ({ErrorType}); serving rates from PostgreSQL for {Seconds} s",
            exception.GetType().Name, PauseAfterFailure.TotalSeconds);
    }
}

// Used when no Redis connection string is configured (tests, minimal setups): every read is a miss.
internal sealed class NoCurrentRateCache : ICurrentRateCache
{
    public Task<ExchangeRateResponse?> GetAsync(CurrencyCode currency, CancellationToken cancellationToken) =>
        Task.FromResult<ExchangeRateResponse?>(null);

    public Task SetAsync(ExchangeRateResponse rate, CancellationToken cancellationToken) => Task.CompletedTask;
}
