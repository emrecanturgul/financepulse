using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Application.Features.ExchangeRates.ImportExchangeRates;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinPulse.Infrastructure.ExchangeRates;

// Keeps the rates table and the Redis cache current. A failed run is logged and retried on the next tick; it never stops the host.
internal sealed class ExchangeRateRefreshService(
    IServiceScopeFactory scopeFactory,
    ExchangeRatesOptions options,
    TimeProvider timeProvider,
    ILogger<ExchangeRateRefreshService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Lets host startup finish before the first (possibly long) import begins.
        await Task.Yield();

        logger.LogInformation("Exchange rate refresh started (every {Minutes} min)", options.RefreshIntervalMinutes);

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.RefreshIntervalMinutes), timeProvider);
        do
        {
            await RefreshOnceAsync(stoppingToken);
        }
        while (await WaitForNextTickAsync(timer, stoppingToken));
    }

    private static async Task<bool> WaitForNextTickAsync(PeriodicTimer timer, CancellationToken stoppingToken)
    {
        try
        {
            return await timer.WaitForNextTickAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }

    private async Task RefreshOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            // A fresh scope per run: the DbContext is scoped and must not live for the whole app lifetime.
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

            var today = timeProvider.GetTurkeyToday();
            var isEmpty = !await db.ExchangeRates.AnyAsync(cancellationToken);

            // An empty database gets the whole history window once; afterwards only the last few days are re-checked.
            var from = isEmpty ? today.AddYears(-options.BackfillYears) : today.AddDays(-options.RecentDays);
            if (isEmpty)
                logger.LogInformation("Exchange rates table is empty; importing {Years} years of history", options.BackfillYears);

            var result = await dispatcher.Send(new ImportExchangeRatesCommand(from, today), cancellationToken);
            logger.LogInformation("Exchange rate refresh finished: fetched {Fetched}, inserted {Inserted}", result.Fetched, result.Inserted);

            await scope.ServiceProvider.GetRequiredService<CurrentExchangeRates>().RefreshCacheAsync(cancellationToken);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown in progress.
        }
        catch (Exception exception)
        {
            // Source or database trouble is expected sometimes (no API key, TCMB down); the next tick tries again.
            logger.LogWarning(exception, "Exchange rate refresh failed; will retry in {Minutes} min", options.RefreshIntervalMinutes);
        }
    }
}
