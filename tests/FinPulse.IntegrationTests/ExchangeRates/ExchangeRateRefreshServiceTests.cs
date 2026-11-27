using System.Collections.Concurrent;
using System.Security.Cryptography;
using FinPulse.Application;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;

namespace FinPulse.IntegrationTests.ExchangeRates;

// Runs the real hosted service from the production registration (BackgroundRefreshEnabled = true) against the test
// database, with a scripted source, a recording cache and a fake clock that drives its PeriodicTimer.
public sealed class ExchangeRateRefreshServiceTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);
    private static readonly DateOnly Today = new(2026, 6, 15);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly ScriptedSource _source = new();
    private readonly RecordingCache _cache = new();
    private readonly ExchangeRatesOptions _options = new()
    {
        Source = ExchangeRateSourceKind.Simulated,
        BackgroundRefreshEnabled = true,
        BackfillYears = 2,
        RecentDays = 5,
        RefreshIntervalMinutes = 60,
        CacheTtlMinutes = 120,
    };

    private ServiceProvider? _provider;

    public async ValueTask InitializeAsync() => await RatesDb.ClearAsync(factory);

    public async ValueTask DisposeAsync()
    {
        if (_provider is not null)
        {
            foreach (var hosted in _provider.GetServices<IHostedService>())
                await hosted.StopAsync(CancellationToken.None);
            await _provider.DisposeAsync();
        }

        await RatesDb.ClearAsync(factory);
    }

    private async Task<BackgroundService> StartServiceAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        // Before AddInfrastructure, which only adds TimeProvider.System when none is registered.
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplication();
        services.AddInfrastructure(factory.ConnectionString, new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        }, ratesOptions: _options);
        services.AddSingleton<IExchangeRateSource>(_source);
        services.AddSingleton<ICurrentRateCache>(_cache);
        _provider = services.BuildServiceProvider();

        var service = (BackgroundService)_provider.GetServices<IHostedService>()
            .Single(s => s.GetType().Name == "ExchangeRateRefreshService");
        await service.StartAsync(CancellationToken.None);
        return service;
    }

    [Fact]
    public async Task Empty_table_imports_the_whole_backfill_window()
    {
        await StartServiceAsync();

        await _cache.WaitForWritesAsync(2).WaitAsync(Timeout);

        Assert.Equal(Today.AddYears(-2), _source.Calls.Min(c => c.From));
        Assert.Equal(Today, _source.Calls.Max(c => c.To));
        Assert.Equal([CurrencyCode.USD, CurrencyCode.EUR], _source.Calls.Select(c => c.Currency).Distinct().Order());
    }

    [Fact]
    public async Task Backfilled_rows_are_stored_and_the_latest_ones_cached()
    {
        await StartServiceAsync();

        await _cache.WaitForWritesAsync(2).WaitAsync(Timeout);

        var stored = await factory.WithDbAsync(db => db.ExchangeRates.CountAsync());
        Assert.Equal(_source.Returned, stored);
        Assert.All(_cache.Writes, r => Assert.Equal(Today, r.Date));
    }

    [Fact]
    public async Task Non_empty_table_re_imports_only_the_recent_days()
    {
        await RatesDb.AddAsync(factory, RatesDb.Rate(CurrencyCode.USD, Today.AddDays(-30), 40m));

        await StartServiceAsync();
        await _cache.WaitForWritesAsync(2).WaitAsync(Timeout);

        Assert.All(_source.Calls, c =>
        {
            Assert.Equal(Today.AddDays(-5), c.From);
            Assert.Equal(Today, c.To);
        });
    }

    [Fact]
    public async Task Failing_source_does_not_stop_the_service_and_the_next_tick_retries()
    {
        _source.FailFirstCall = true;
        var service = await StartServiceAsync();
        await _source.FirstCall.WaitAsync(Timeout);

        // One refresh interval later the timer ticks and the second run succeeds.
        _clock.Advance(TimeSpan.FromMinutes(_options.RefreshIntervalMinutes));
        await _cache.WaitForWritesAsync(2).WaitAsync(Timeout);

        Assert.False(service.ExecuteTask!.IsCompleted);
        Assert.True(_source.Calls.Count > 1);
    }

    [Fact]
    public async Task Next_tick_runs_another_refresh()
    {
        await StartServiceAsync();
        await _cache.WaitForWritesAsync(2).WaitAsync(Timeout);

        _clock.Advance(TimeSpan.FromMinutes(_options.RefreshIntervalMinutes));
        await _cache.WaitForWritesAsync(4).WaitAsync(Timeout);

        // The second run sees a non-empty table, so it asks only for the recent window.
        Assert.Contains(_source.Calls, c => c.From == Today.AddDays(-5));
    }

    // Returns a constant rate for every weekday of the requested range; can fail once like a downed TCMB.
    private sealed class ScriptedSource : IExchangeRateSource
    {
        private readonly TaskCompletionSource _firstCall = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _returned;

        public bool FailFirstCall { get; set; }
        public ConcurrentQueue<(CurrencyCode Currency, DateOnly From, DateOnly To)> Calls { get; } = new();
        public Task FirstCall => _firstCall.Task;
        public int Returned => _returned;

        public string Name => "Senaryo";

        public Task<IReadOnlyList<SourceRate>> GetRatesAsync(CurrencyCode currency, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            Calls.Enqueue((currency, from, to));
            var first = _firstCall.TrySetResult();
            if (first && FailFirstCall)
                throw new HttpRequestException("Simulated TCMB outage.");

            var rates = new List<SourceRate>();
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                    rates.Add(new SourceRate(day, 40m, 40.1m));
            }

            Interlocked.Add(ref _returned, rates.Count);
            return Task.FromResult<IReadOnlyList<SourceRate>>(rates);
        }
    }

    private sealed class RecordingCache : ICurrentRateCache
    {
        private readonly Lock _gate = new();
        private readonly List<(int Count, TaskCompletionSource Signal)> _waiters = [];

        public ConcurrentQueue<ExchangeRateResponse> Writes { get; } = new();

        public Task<ExchangeRateResponse?> GetAsync(CurrencyCode currency, CancellationToken cancellationToken) =>
            Task.FromResult<ExchangeRateResponse?>(null);

        public Task SetAsync(ExchangeRateResponse rate, CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                Writes.Enqueue(rate);
                foreach (var waiter in _waiters.Where(w => Writes.Count >= w.Count))
                    waiter.Signal.TrySetResult();
            }

            return Task.CompletedTask;
        }

        public Task WaitForWritesAsync(int count)
        {
            lock (_gate)
            {
                var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                if (Writes.Count >= count)
                    signal.SetResult();
                else
                    _waiters.Add((count, signal));
                return signal.Task;
            }
        }
    }
}
