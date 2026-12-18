using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Realtime;
using FinPulse.Application.Common;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace FinPulse.Infrastructure.ExchangeRates;

// Development demo: moves the latest simulated USD and EUR rates a little every few seconds and tells the browsers.
// Registered only for the Simulated source in a development host, so real TCMB rows are never rewritten.
internal sealed class DemoRateTickerService(
    IServiceScopeFactory scopeFactory,
    ExchangeRatesOptions options,
    TimeProvider timeProvider,
    ILogger<DemoRateTickerService> logger) : BackgroundService
{
    private static readonly CurrencyCode[] Currencies = [CurrencyCode.USD, CurrencyCode.EUR];

    // Buying rate when the walk of a (currency, day) began.
    private readonly Dictionary<(CurrencyCode, DateOnly), decimal> _anchors = [];

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await Task.Yield();

        logger.LogInformation("Demo rate ticker started (every {Seconds} s)", options.DemoTickSeconds);

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.DemoTickSeconds), timeProvider);
        try
        {
            while (await timer.WaitForNextTickAsync(stoppingToken))
                await TickOnceAsync(stoppingToken);
        }
        catch (OperationCanceledException)
        {
            // Shutdown in progress.
        }
    }

    private async Task TickOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
            var today = timeProvider.GetTurkeyToday();

            var changed = false;
            foreach (var currency in Currencies)
            {
                // On a weekend there is no row for today; the latest published day moves instead.
                var row = await db.ExchangeRates
                    .Where(r => r.Currency == currency && r.Date <= today)
                    .OrderByDescending(r => r.Date)
                    .FirstOrDefaultAsync(cancellationToken);

                if (row is null || row.Source != SimulatedExchangeRateSource.SourceName)
                    continue;

                var key = (currency, row.Date);
                if (!_anchors.TryGetValue(key, out var anchor))
                    _anchors[key] = anchor = row.BuyingRate;

                var (buying, selling) = DemoRateWalk.Step(row.BuyingRate, row.SellingRate, anchor, Random.Shared.NextDouble() * 2 - 1);
                row.ChangeRates(buying, selling);
                changed = true;
            }

            if (!changed)
                return;

            await db.SaveChangesAsync(cancellationToken);

            var currentRates = scope.ServiceProvider.GetRequiredService<CurrentExchangeRates>();
            var rates = await currentRates.RefreshCacheAsync(cancellationToken);

            var stored = timeProvider.GetTimestamp();
            var notifier = scope.ServiceProvider.GetRequiredService<IRealtimeNotifier>();
            await RealtimeSafety.TrySendAsync(() => notifier.RatesUpdatedAsync(rates, stored, cancellationToken), logger, "ratesUpdated");
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            // Shutdown in progress.
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Demo rate tick failed; will try again in {Seconds} s", options.DemoTickSeconds);
        }
    }
}
