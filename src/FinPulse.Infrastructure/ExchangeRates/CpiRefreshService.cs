using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Inflation;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Application.Features.Inflation.ImportCpi;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinPulse.Infrastructure.ExchangeRates;

// Keeps the monthly CPI table current. Without an EVDS key it only logs a warning; a failed run never stops the host.
internal sealed class CpiRefreshService(
    IServiceScopeFactory scopeFactory,
    ExchangeRatesOptions options,
    TimeProvider timeProvider,
    ILogger<CpiRefreshService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        // Lets host startup finish before the first import begins.
        await Task.Yield();

        using var timer = new PeriodicTimer(TimeSpan.FromHours(options.CpiRefreshIntervalHours), timeProvider);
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
            await using var scope = scopeFactory.CreateAsyncScope();
            var source = scope.ServiceProvider.GetRequiredService<ICpiSource>();

            if (!source.IsConfigured)
            {
                logger.LogWarning("CPI refresh skipped: Evds:ApiKey is not configured, so real-value reports have no inflation data");
                return;
            }

            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var dispatcher = scope.ServiceProvider.GetRequiredService<IDispatcher>();

            var today = timeProvider.GetTurkeyToday();
            var isEmpty = !await db.CpiIndexValues.AnyAsync(cancellationToken);

            var from = isEmpty
                ? today.AddYears(-options.CpiBackfillYears)
                : new DateOnly(today.Year, today.Month, 1).AddMonths(-options.CpiRecentMonths);
            if (isEmpty)
                logger.LogInformation("CPI table is empty; importing {Years} years of history", options.CpiBackfillYears);

            var result = await dispatcher.Send(new ImportCpiCommand(from, today), cancellationToken);
            logger.LogInformation("CPI refresh finished: fetched {Fetched}, inserted {Inserted}, updated {Updated}",
                result.Fetched, result.Inserted, result.Updated);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown in progress.
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "CPI refresh failed; will retry in {Hours} h", options.CpiRefreshIntervalHours);
        }
    }
}
