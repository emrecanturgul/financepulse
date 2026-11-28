using System.Collections.Concurrent;
using System.Security.Cryptography;
using FinPulse.Application;
using FinPulse.Application.Abstractions.Inflation;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Inflation;
using FinPulse.Application.Features.Inflation.ImportCpi;
using FinPulse.Infrastructure;
using FinPulse.Infrastructure.Authentication;
using FinPulse.Infrastructure.ExchangeRates;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Time.Testing;

namespace FinPulse.IntegrationTests.ExchangeRates;

// The import command and the daily refresh service against the test database, with a scripted source standing in
// for EVDS. A live EVDS call is not part of these tests.
public sealed class CpiImportTests(ApiFactory factory) : IAsyncLifetime
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(60);

    private readonly FakeTimeProvider _clock = new(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
    private readonly ScriptedCpiSource _source = new();
    private readonly CapturingLoggerProvider _logs = new();
    private readonly ExchangeRatesOptions _options = new()
    {
        Source = ExchangeRateSourceKind.Simulated,
        BackgroundRefreshEnabled = true,
        CpiBackfillYears = 3,
        CpiRecentMonths = 4,
    };

    private ServiceProvider? _provider;

    public async ValueTask InitializeAsync() => await CpiDb.ClearAsync(factory);

    public async ValueTask DisposeAsync()
    {
        if (_provider is not null)
        {
            foreach (var hosted in _provider.GetServices<IHostedService>())
                await hosted.StopAsync(CancellationToken.None);
            await _provider.DisposeAsync();
        }

        await CpiDb.ClearAsync(factory);
    }

    private ServiceProvider BuildProvider()
    {
        var services = new ServiceCollection();
        services.AddLogging(logging => logging.AddProvider(_logs));
        services.AddSingleton<TimeProvider>(_clock);
        services.AddApplication();
        services.AddInfrastructure(factory.ConnectionString, new JwtOptions
        {
            Issuer = "test",
            Audience = "test",
            SigningKey = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        }, ratesOptions: _options);
        services.AddSingleton<ICpiSource>(_source);
        return _provider ??= services.BuildServiceProvider();
    }

    private async Task<ImportCpiResponse> ImportAsync(DateOnly from, DateOnly to)
    {
        await using var scope = BuildProvider().CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<IDispatcher>().Send(new ImportCpiCommand(from, to), CancellationToken.None);
    }

    private Task<List<(DateOnly Month, decimal Value)>> StoredAsync() => factory.WithDbAsync(async db =>
        (await db.CpiIndexValues.OrderBy(x => x.Month).ToListAsync()).Select(x => (x.Month, x.Value)).ToList());

    [Fact]
    public async Task Import_stores_each_published_month_under_the_series_code()
    {
        _source.Add(2026, 1, 101m).Add(2026, 2, 102m).Add(2026, 3, 103m);

        var result = await ImportAsync(new DateOnly(2026, 1, 15), new DateOnly(2026, 3, 20));

        Assert.Equal(new ImportCpiResponse(3, 3, 0, 0), result);
        Assert.Equal(
            [(new DateOnly(2026, 1, 1), 101m), (new DateOnly(2026, 2, 1), 102m), (new DateOnly(2026, 3, 1), 103m)],
            await StoredAsync());
        var series = await factory.WithDbAsync(db => db.CpiIndexValues.Select(x => x.SeriesCode).Distinct().ToListAsync());
        Assert.Equal([CpiSeries.Turkey], series);
    }

    [Fact]
    public async Task Import_is_idempotent_and_updates_revised_values()
    {
        _source.Add(2026, 1, 101m).Add(2026, 2, 102m);
        await ImportAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1));

        var again = await ImportAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1));
        Assert.Equal(new ImportCpiResponse(2, 0, 0, 2), again);

        _source.Clear().Add(2026, 1, 101m).Add(2026, 2, 102.5m).Add(2026, 3, 103m);
        var revised = await ImportAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 3, 1));

        Assert.Equal(new ImportCpiResponse(3, 1, 1, 1), revised);
        Assert.Equal([101m, 102.5m, 103m], (await StoredAsync()).Select(x => x.Value));
    }

    [Fact]
    public async Task Months_outside_the_requested_range_are_ignored()
    {
        _source.Add(2025, 12, 99m).Add(2026, 1, 101m).Add(2026, 4, 104m);

        await ImportAsync(new DateOnly(2026, 1, 1), new DateOnly(2026, 2, 1));

        Assert.Equal([new DateOnly(2026, 1, 1)], (await StoredAsync()).Select(x => x.Month));
    }

    [Fact]
    public async Task Empty_table_backfills_the_configured_years()
    {
        _source.Add(2026, 10, 130m);
        await StartRefreshAsync();

        await _source.FirstCall.WaitAsync(Timeout);

        var call = _source.Calls.First();
        Assert.Equal(new DateOnly(2023, 11, 1), call.From);
        Assert.Equal(new DateOnly(2026, 11, 1), call.To);
    }

    [Fact]
    public async Task Non_empty_table_re_imports_only_the_recent_months()
    {
        await CpiDb.AddAsync(factory, (2026, 9, 128m));
        _source.Add(2026, 10, 130m);
        await StartRefreshAsync();

        await _source.FirstCall.WaitAsync(Timeout);

        Assert.Equal(new DateOnly(2026, 7, 1), _source.Calls.First().From);
        // The worker saves after the call returns, so wait for the stored result.
        await WaitUntilAsync(async () => (await StoredAsync()).Count == 2);
        Assert.Equal([128m, 130m], (await StoredAsync()).Select(x => x.Value));
    }

    [Fact]
    public async Task Missing_api_key_logs_a_warning_and_skips_without_stopping_the_service()
    {
        _source.Configured = false;
        var service = await StartRefreshAsync();

        await WaitUntilAsync(() => Task.FromResult(_logs.Entries.Any(e => e.Level == LogLevel.Warning && e.Message.Contains("CPI refresh skipped"))));

        Assert.Empty(_source.Calls);
        Assert.False(service.ExecuteTask!.IsCompleted);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Failing_source_does_not_stop_the_service_and_the_next_tick_retries()
    {
        _source.FailFirstCall = true;
        _source.Add(2026, 10, 130m);
        var service = await StartRefreshAsync();
        await _source.FirstCall.WaitAsync(Timeout);
        await WaitUntilAsync(() => Task.FromResult(_logs.Entries.Any(e => e.Level == LogLevel.Warning && e.Message.Contains("CPI refresh failed"))));

        _clock.Advance(TimeSpan.FromHours(_options.CpiRefreshIntervalHours));
        await WaitUntilAsync(async () => (await StoredAsync()).Count == 1);

        Assert.False(service.ExecuteTask!.IsCompleted);
    }

    private async Task<BackgroundService> StartRefreshAsync()
    {
        var provider = BuildProvider();
        var service = (BackgroundService)provider.GetServices<IHostedService>().Single(s => s.GetType().Name == "CpiRefreshService");
        await service.StartAsync(CancellationToken.None);
        return service;
    }

    private static async Task WaitUntilAsync(Func<Task<bool>> condition)
    {
        var deadline = DateTime.UtcNow + Timeout;
        while (!await condition())
        {
            if (DateTime.UtcNow > deadline)
                throw new TimeoutException("Condition was not met in time.");
            await Task.Delay(50);
        }
    }

    private sealed class ScriptedCpiSource : ICpiSource
    {
        private readonly TaskCompletionSource _firstCall = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly List<SourceCpi> _values = [];

        public bool Configured { get; set; } = true;
        public bool FailFirstCall { get; set; }
        public ConcurrentQueue<(DateOnly From, DateOnly To)> Calls { get; } = new();
        public Task FirstCall => _firstCall.Task;

        public string Name => "Senaryo";
        public string SeriesCode => CpiSeries.Turkey;
        public bool IsConfigured => Configured;

        public ScriptedCpiSource Add(int year, int month, decimal value)
        {
            _values.Add(new SourceCpi(new DateOnly(year, month, 1), value));
            return this;
        }

        public ScriptedCpiSource Clear()
        {
            _values.Clear();
            return this;
        }

        public Task<IReadOnlyList<SourceCpi>> GetMonthlyAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken)
        {
            Calls.Enqueue((from, to));
            var first = _firstCall.TrySetResult();
            if (first && FailFirstCall)
                throw new HttpRequestException("Simulated EVDS outage.");

            return Task.FromResult<IReadOnlyList<SourceCpi>>(_values.ToList());
        }
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider
    {
        public ConcurrentQueue<(LogLevel Level, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => new CapturingLogger(Entries);

        public void Dispose()
        {
        }

        private sealed class CapturingLogger(ConcurrentQueue<(LogLevel Level, string Message)> entries) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

            public bool IsEnabled(LogLevel logLevel) => true;

            public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
                entries.Enqueue((logLevel, formatter(state, exception)));
        }
    }
}
