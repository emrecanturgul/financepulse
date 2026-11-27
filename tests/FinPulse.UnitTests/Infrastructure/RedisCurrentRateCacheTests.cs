using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.UnitTests.Infrastructure;

public sealed class RedisCurrentRateCacheTests
{
    private static readonly ExchangeRateResponse Usd = new(CurrencyCode.USD, new DateOnly(2026, 11, 26), 42.1234m, 42.2076m, "Simülasyon");

    private readonly ManualTimeProvider _clock = new(new DateTimeOffset(2026, 11, 27, 9, 0, 0, TimeSpan.Zero));
    private readonly FakeDistributedCache _redis = new();
    private readonly ICurrentRateCache _cache;

    public RedisCurrentRateCacheTests()
    {
        // Any Redis connection string selects RedisCurrentRateCache; the fake replaces the real Redis client, so nothing connects.
        _cache = TestServices.Build(_clock, redisConnectionString: "127.0.0.1:1",
                overrides: services => services.AddSingleton<IDistributedCache>(_redis))
            .GetRequiredService<ICurrentRateCache>();
    }

    [Fact]
    public void A_redis_connection_string_selects_the_redis_cache()
    {
        Assert.Equal("RedisCurrentRateCache", _cache.GetType().Name);
    }

    [Fact]
    public void No_redis_connection_string_selects_the_always_miss_cache()
    {
        var cache = TestServices.Build().GetRequiredService<ICurrentRateCache>();

        Assert.Equal("NoCurrentRateCache", cache.GetType().Name);
    }

    [Fact]
    public async Task Stored_rate_round_trips_unchanged()
    {
        await _cache.SetAsync(Usd, CancellationToken.None);

        Assert.Equal(Usd, await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None));
    }

    [Fact]
    public async Task Each_currency_has_its_own_entry()
    {
        await _cache.SetAsync(Usd, CancellationToken.None);

        Assert.Null(await _cache.GetAsync(CurrencyCode.EUR, CancellationToken.None));
    }

    [Fact]
    public async Task Entries_expire_after_the_configured_ttl()
    {
        await _cache.SetAsync(Usd, CancellationToken.None);

        Assert.Equal(TimeSpan.FromMinutes(120), _redis.LastOptions!.AbsoluteExpirationRelativeToNow);
    }

    [Fact]
    public async Task Get_returns_null_when_redis_fails()
    {
        _redis.Fail = true;

        Assert.Null(await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None));
    }

    [Fact]
    public async Task Set_swallows_a_redis_failure()
    {
        _redis.Fail = true;

        await _cache.SetAsync(Usd, CancellationToken.None);

        Assert.Equal(1, _redis.Calls);
    }

    [Fact]
    public async Task Unreadable_entry_counts_as_a_miss()
    {
        _redis.Store["rates:current:USD"] = "not json"u8.ToArray();

        Assert.Null(await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None));
    }

    [Fact]
    public async Task After_a_failure_redis_is_skipped_for_30_seconds()
    {
        _redis.Fail = true;
        await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None);
        _redis.Fail = false;

        _clock.Advance(TimeSpan.FromSeconds(29));
        await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None);
        await _cache.SetAsync(Usd, CancellationToken.None);

        Assert.Equal(1, _redis.Calls);
    }

    [Fact]
    public async Task Redis_is_tried_again_once_the_pause_is_over()
    {
        _redis.Fail = true;
        await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None);
        _redis.Fail = false;
        _redis.Store["rates:current:USD"] = System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(Usd);

        _clock.Advance(TimeSpan.FromSeconds(31));

        Assert.Equal(Usd, await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None));
    }

    [Fact]
    public async Task Caller_cancellation_of_a_read_is_not_swallowed()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _cache.GetAsync(CurrencyCode.USD, cancelled.Token));
    }

    [Fact]
    public async Task Caller_cancellation_of_a_write_is_not_swallowed()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _cache.SetAsync(Usd, cancelled.Token));
    }

    [Fact]
    public async Task Caller_cancellation_does_not_pause_redis()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _cache.GetAsync(CurrencyCode.USD, cancelled.Token));

        await _cache.SetAsync(Usd, CancellationToken.None);

        Assert.Equal(Usd, await _cache.GetAsync(CurrencyCode.USD, CancellationToken.None));
    }

    // In-memory stand-in for Redis that can be switched to fail like a downed server.
    private sealed class FakeDistributedCache : IDistributedCache
    {
        public Dictionary<string, byte[]> Store { get; } = [];
        public bool Fail { get; set; }
        public int Calls { get; private set; }
        public DistributedCacheEntryOptions? LastOptions { get; private set; }

        public Task<byte[]?> GetAsync(string key, CancellationToken token = default)
        {
            Enter(token);
            return Task.FromResult(Store.GetValueOrDefault(key));
        }

        public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default)
        {
            Enter(token);
            Store[key] = value;
            LastOptions = options;
            return Task.CompletedTask;
        }

        private void Enter(CancellationToken token)
        {
            Calls++;
            token.ThrowIfCancellationRequested();
            if (Fail)
                throw new InvalidOperationException("Simulated Redis outage.");
        }

        public byte[]? Get(string key) => throw new NotSupportedException();
        public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => throw new NotSupportedException();
        public void Refresh(string key) => throw new NotSupportedException();
        public Task RefreshAsync(string key, CancellationToken token = default) => throw new NotSupportedException();
        public void Remove(string key) => throw new NotSupportedException();
        public Task RemoveAsync(string key, CancellationToken token = default) => throw new NotSupportedException();
    }
}
