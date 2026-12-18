using System.Collections.Concurrent;
using System.Security.Cryptography;
using FinPulse.Application;
using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Time.Testing;
using static FinPulse.IntegrationTests.Infrastructure.AuthApi;

namespace FinPulse.IntegrationTests.Realtime;

// The real refresh service (production registration) pushes through the test host's SignalR hub:
// a company's browser must hear ratesUpdated only when a refresh changed the stored rates.
public sealed class RatesUpdatedPublishTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 6, 15, 12, 0, 0, TimeSpan.Zero));
    private readonly WeekdaySource _source = new();
    private readonly CacheWrites _cache = new();
    private ServiceProvider? _provider;

    public async ValueTask InitializeAsync()
    {
        await RatesDb.ClearAsync(factory);
        factory.Notifier.Reset();
    }

    public async ValueTask DisposeAsync()
    {
        if (_provider is not null)
        {
            foreach (var hosted in _provider.GetServices<IHostedService>())
                await hosted.StopAsync(CancellationToken.None);
            await _provider.DisposeAsync();
        }

        await RatesDb.ClearAsync(factory);
        factory.Notifier.Reset();
    }

    private async Task StartRefreshAsync()
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplication();
        services.AddInfrastructure(factory.ConnectionString, new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        }, ratesOptions: new ExchangeRatesOptions
        {
            Source = ExchangeRateSourceKind.Simulated,
            BackgroundRefreshEnabled = true,
            BackfillYears = 1,
            RecentDays = 5,
            RefreshIntervalMinutes = 60,
            CacheTtlMinutes = 120,
        });
        services.AddSingleton<IExchangeRateSource>(_source);
        services.AddSingleton<ICurrentRateCache>(_cache);
        // The test host's notifier: the message really travels through its SignalR hub.
        services.AddSingleton(factory.Services.GetRequiredService<FinPulse.Application.Abstractions.Realtime.IRealtimeNotifier>());
        _provider = services.BuildServiceProvider();

        var service = _provider.GetServices<IHostedService>().Single(s => s.GetType().Name == "ExchangeRateRefreshService");
        await service.StartAsync(CancellationToken.None);
    }

    [Fact]
    public async Task Refresh_that_changes_rates_is_pushed_and_one_that_changes_nothing_is_not()
    {
        var manager = await RegisterAsync(factory.CreateApiClient());
        await using var listener = new HubListener(factory, manager.AccessToken);
        await listener.StartAsync();

        // 1st refresh: empty table -> history imported -> rates changed.
        await StartRefreshAsync();
        var first = await listener.NextAsync("ratesUpdated");
        Assert.Equal(2, first.GetProperty("rates").GetArrayLength());
        Assert.Equal("2026-06-15", first.GetProperty("rates")[0].GetProperty("date").GetString());
        Assert.Equal("USD", first.GetProperty("rates")[0].GetProperty("currency").GetString());

        // The cache already holds the new rates when the message goes out (a GET right after sees them).
        Assert.True(_cache.Writes >= 2);

        // 2nd refresh, same day: the source returns what is stored -> nothing changed -> silence.
        var writesBefore = _cache.Writes;
        _clock.Advance(TimeSpan.FromMinutes(60));
        await _cache.WaitForWritesAsync(writesBefore + 2).WaitAsync(Timeout);
        await Task.Delay(500);
        Assert.Empty(listener.ReceivedMethods);
        Assert.Equal(1, factory.Notifier.RatesCalls);

        // 3rd refresh, next weekday: a new day is published -> changed -> message.
        writesBefore = _cache.Writes;
        _clock.Advance(TimeSpan.FromHours(24));
        var next = await listener.NextAsync("ratesUpdated");
        Assert.Equal("2026-06-16", next.GetProperty("rates")[0].GetProperty("date").GetString());
        Assert.True(_cache.Writes >= writesBefore + 2);
        Assert.Equal(2, factory.Notifier.RatesCalls);
    }

    [Fact]
    public async Task A_failing_notifier_does_not_break_the_refresh()
    {
        factory.Notifier.FailWith = new InvalidOperationException("push is down");

        await StartRefreshAsync();
        await _cache.WaitForWritesAsync(2).WaitAsync(Timeout);
        // Give the (swallowed) push a moment, then the next tick must still run normally.
        await Task.Delay(300);
        _clock.Advance(TimeSpan.FromHours(24));
        await _cache.WaitForWritesAsync(4).WaitAsync(Timeout);

        // The cache is written just before the push, so the second attempt may still be in flight.
        await WaitForAsync(() => factory.Notifier.RatesCalls >= 2);
        Assert.Equal(2, factory.Notifier.RatesCalls);
    }

    private static async Task WaitForAsync(Func<bool> condition)
    {
        using var cts = new CancellationTokenSource(Timeout);
        while (!condition())
            await Task.Delay(20, cts.Token);
    }

    // A constant price on every weekday of the requested range.
    private sealed class WeekdaySource : IExchangeRateSource
    {
        public string Name => "Senaryo";

        public Task<IReadOnlyList<SourceRate>> GetRatesAsync(CurrencyCode currency, DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            var rates = new List<SourceRate>();
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                if (day.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday))
                    rates.Add(new SourceRate(day, 40m, 40.1m));
            }

            return Task.FromResult<IReadOnlyList<SourceRate>>(rates);
        }
    }

    // Counts cache writes; RefreshCacheAsync writes both currencies at the end of every refresh.
    private sealed class CacheWrites : ICurrentRateCache
    {
        private readonly Lock _gate = new();
        private readonly List<(int Count, TaskCompletionSource Signal)> _waiters = [];
        private int _writes;

        public int Writes => Volatile.Read(ref _writes);

        public Task<FinPulse.Application.Features.ExchangeRates.ExchangeRateResponse?> GetAsync(CurrencyCode currency, CancellationToken cancellationToken) =>
            Task.FromResult<FinPulse.Application.Features.ExchangeRates.ExchangeRateResponse?>(null);

        public Task SetAsync(FinPulse.Application.Features.ExchangeRates.ExchangeRateResponse rate, CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                _writes++;
                foreach (var waiter in _waiters.Where(w => _writes >= w.Count))
                    waiter.Signal.TrySetResult();
            }

            return Task.CompletedTask;
        }

        public Task WaitForWritesAsync(int count)
        {
            lock (_gate)
            {
                var signal = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
                if (_writes >= count)
                    signal.SetResult();
                else
                    _waiters.Add((count, signal));
                return signal.Task;
            }
        }
    }
}
