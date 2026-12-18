using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Application.Common;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.ExchangeRates;

// Cache-aside read of the latest rate per currency: cache first, then PostgreSQL, then fill the cache.
public sealed class CurrentExchangeRates(ICurrentRateCache cache, ExchangeRateLookup lookup, TimeProvider timeProvider)
{
    private static readonly CurrencyCode[] Currencies = [CurrencyCode.USD, CurrencyCode.EUR];

    public async Task<IReadOnlyList<ExchangeRateResponse>> GetAsync(CancellationToken cancellationToken)
    {
        var result = new List<ExchangeRateResponse>(Currencies.Length);

        foreach (var currency in Currencies)
        {
            var rate = await cache.GetAsync(currency, cancellationToken);

            if (rate is null)
            {
                rate = await LoadFromDatabaseAsync(currency, cancellationToken);
                if (rate is not null)
                    await cache.SetAsync(rate, cancellationToken);
            }

            if (rate is not null)
                result.Add(rate);
        }

        return result;
    }

    // The latest rates straight from the database (the truth), bypassing the cache.
    public async Task<IReadOnlyList<ExchangeRateResponse>> LoadLatestAsync(CancellationToken cancellationToken)
    {
        var result = new List<ExchangeRateResponse>(Currencies.Length);
        foreach (var currency in Currencies)
        {
            var rate = await LoadFromDatabaseAsync(currency, cancellationToken);
            if (rate is not null)
                result.Add(rate);
        }

        return result;
    }

    // Called after a successful import: the database is the truth, so the cache is overwritten from it.
    // Returns what was cached, so callers can tell whether anything changed.
    public async Task<IReadOnlyList<ExchangeRateResponse>> RefreshCacheAsync(CancellationToken cancellationToken)
    {
        var latest = await LoadLatestAsync(cancellationToken);
        foreach (var rate in latest)
            await cache.SetAsync(rate, cancellationToken);

        return latest;
    }

    private async Task<ExchangeRateResponse?> LoadFromDatabaseAsync(CurrencyCode currency, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetTurkeyToday();
        var rate = await lookup.FindOnOrBeforeAsync(currency, today, cancellationToken);
        return rate is null ? null : ExchangeRateResponse.From(rate);
    }
}
