using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure.Persistence;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Time.Testing;

namespace FinPulse.IntegrationTests.ExchangeRates;

// Cache-aside logic against the real PostgreSQL lookup, with a scripted cache.
public sealed class CurrentExchangeRatesTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly DateOnly Today = new(2026, 11, 27);
    private readonly ScriptedCache _cache = new();
    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 27, 10, 0, 0, TimeSpan.Zero));

    public async ValueTask InitializeAsync() => await RatesDb.ClearAsync(factory);

    public async ValueTask DisposeAsync() => await RatesDb.ClearAsync(factory);

    private async Task<T> WithRatesAsync<T>(Func<CurrentExchangeRates, Task<T>> action)
    {
        await using var scope = factory.Services.CreateAsyncScope();
        var lookup = scope.ServiceProvider.GetRequiredService<ExchangeRateLookup>();
        return await action(new CurrentExchangeRates(_cache, lookup, _clock));
    }

    private static ExchangeRateResponse Cached(CurrencyCode currency, decimal buying) =>
        new(currency, Today.AddDays(-1), buying, buying + 0.1m, "Cache");

    [Fact]
    public async Task Cache_hit_never_queries_the_database()
    {
        _cache.Entries[CurrencyCode.USD] = Cached(CurrencyCode.USD, 40m);
        _cache.Entries[CurrencyCode.EUR] = Cached(CurrencyCode.EUR, 45m);
        // Any query through this context fails at once (nothing listens on port 1), so a hit must not touch it.
        await using var unreachable = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>()
            .UseNpgsql("Host=127.0.0.1;Port=1;Database=none;Username=none;Password=none;Timeout=2").Options);
        var rates = new CurrentExchangeRates(_cache, new ExchangeRateLookup(unreachable), _clock);

        var result = await rates.GetAsync(CancellationToken.None);

        Assert.Equal([_cache.Entries[CurrencyCode.USD], _cache.Entries[CurrencyCode.EUR]], result);
        Assert.Empty(_cache.Writes);
    }

    [Fact]
    public async Task Cache_miss_reads_the_database_and_fills_the_cache()
    {
        await RatesDb.AddAsync(factory,
            RatesDb.Rate(CurrencyCode.USD, Today.AddDays(-2), 42.00m),
            RatesDb.Rate(CurrencyCode.EUR, Today.AddDays(-2), 48.00m));

        var result = await WithRatesAsync(r => r.GetAsync(CancellationToken.None));

        Assert.Equal([42.00m, 48.00m], result.Select(r => r.BuyingRate));
        Assert.Equal(result, _cache.Writes);
    }

    [Fact]
    public async Task Partial_hit_reads_only_the_missing_currency_from_the_database()
    {
        _cache.Entries[CurrencyCode.USD] = Cached(CurrencyCode.USD, 40m);
        await RatesDb.AddAsync(factory,
            RatesDb.Rate(CurrencyCode.USD, Today.AddDays(-2), 42.00m),
            RatesDb.Rate(CurrencyCode.EUR, Today.AddDays(-2), 48.00m));

        var result = await WithRatesAsync(r => r.GetAsync(CancellationToken.None));

        Assert.Equal([40m, 48.00m], result.Select(r => r.BuyingRate));
        Assert.Equal(CurrencyCode.EUR, Assert.Single(_cache.Writes).Currency);
    }

    [Fact]
    public async Task No_data_anywhere_gives_an_empty_list_and_caches_nothing()
    {
        var result = await WithRatesAsync(r => r.GetAsync(CancellationToken.None));

        Assert.Empty(result);
        Assert.Empty(_cache.Writes);
    }

    [Fact]
    public async Task Refresh_overwrites_stale_cache_entries_from_the_database()
    {
        _cache.Entries[CurrencyCode.USD] = Cached(CurrencyCode.USD, 30m);
        await RatesDb.AddAsync(factory, RatesDb.Rate(CurrencyCode.USD, Today, 43.00m));

        await WithRatesAsync(async r =>
        {
            await r.RefreshCacheAsync(CancellationToken.None);
            return 0;
        });

        Assert.Equal(43.00m, _cache.Entries[CurrencyCode.USD].BuyingRate);
        Assert.Equal(Today, _cache.Entries[CurrencyCode.USD].Date);
    }

    [Fact]
    public async Task Refresh_leaves_a_currency_without_data_untouched()
    {
        var stale = Cached(CurrencyCode.EUR, 30m);
        _cache.Entries[CurrencyCode.EUR] = stale;

        await WithRatesAsync(async r =>
        {
            await r.RefreshCacheAsync(CancellationToken.None);
            return 0;
        });

        Assert.Same(stale, _cache.Entries[CurrencyCode.EUR]);
        Assert.Empty(_cache.Writes);
    }

    private sealed class ScriptedCache : ICurrentRateCache
    {
        public Dictionary<CurrencyCode, ExchangeRateResponse> Entries { get; } = [];
        public List<ExchangeRateResponse> Writes { get; } = [];

        public Task<ExchangeRateResponse?> GetAsync(CurrencyCode currency, CancellationToken cancellationToken) =>
            Task.FromResult(Entries.GetValueOrDefault(currency));

        public Task SetAsync(ExchangeRateResponse rate, CancellationToken cancellationToken)
        {
            Writes.Add(rate);
            Entries[rate.Currency] = rate;
            return Task.CompletedTask;
        }
    }
}
