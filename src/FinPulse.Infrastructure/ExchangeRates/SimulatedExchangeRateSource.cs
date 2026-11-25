using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Infrastructure.ExchangeRates;

// Demo rates: TCMB publishes once a day, which makes a live demo look frozen. Every value is a pure function of
// (currency, date), so re-imports are identical and nothing needs to be remembered between runs.
internal sealed class SimulatedExchangeRateSource : IExchangeRateSource
{
    // Stored in ExchangeRate.Source so simulated rows can never pass as TCMB data.
    public const string SourceName = "Simülasyon";

    private static readonly DateOnly Anchor = new(2023, 1, 1);

    // TRY lost value steadily: roughly 18.7 per USD at the anchor, growing about 0.06% per day (about 43 by late 2026).
    private const double UsdAtAnchor = 18.7;
    private const double DailyDrift = 0.000585;

    // Daily noise of up to +-0.4%, and a bank spread of 0.2%.
    private const double NoiseAmplitude = 0.004;
    private const double SellingSpread = 0.002;

    public string Name => SourceName;

    public Task<IReadOnlyList<SourceRate>> GetRatesAsync(
        CurrencyCode currency, DateOnly from, DateOnly to, CancellationToken cancellationToken)
    {
        if (currency == CurrencyCode.TRY)
            throw new ArgumentException("TRY has no exchange rate.", nameof(currency));

        var rates = new List<SourceRate>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            // Like TCMB, nothing is published on weekends.
            if (date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday)
                continue;

            var buying = Math.Round((decimal)Level(currency, date), 4, MidpointRounding.ToEven);
            var selling = Math.Round(buying * (decimal)(1 + SellingSpread), 4, MidpointRounding.ToEven);
            rates.Add(new SourceRate(date, buying, selling));
        }

        return Task.FromResult<IReadOnlyList<SourceRate>>(rates);
    }

    private static double Level(CurrencyCode currency, DateOnly date)
    {
        var days = date.DayNumber - Anchor.DayNumber;
        var usdTrend = UsdAtAnchor * Math.Exp(DailyDrift * days);
        if (currency == CurrencyCode.USD)
            return usdTrend * (1 + Noise(CurrencyCode.USD, date));

        // EUR/USD wanders slowly around 1.08 with a yearly swing, so EUR is not a scaled copy of USD.
        var eurUsd = 1.08 + 0.04 * Math.Sin(2 * Math.PI * days / 365.0);
        return usdTrend * eurUsd * (1 + Noise(CurrencyCode.EUR, date));
    }

    // string.GetHashCode is randomized per process, so a small fixed mixer (splitmix64) keeps the noise stable.
    private static double Noise(CurrencyCode currency, DateOnly date)
    {
        var x = (ulong)date.DayNumber * 4UL + (ulong)currency;
        unchecked
        {
            x += 0x9E3779B97F4A7C15UL;
            x = (x ^ (x >> 30)) * 0xBF58476D1CE4E5B9UL;
            x = (x ^ (x >> 27)) * 0x94D049BB133111EBUL;
            x ^= x >> 31;
        }

        var unit = (x >> 11) / (double)(1UL << 53); // [0, 1)
        return (unit * 2 - 1) * NoiseAmplitude;
    }
}
