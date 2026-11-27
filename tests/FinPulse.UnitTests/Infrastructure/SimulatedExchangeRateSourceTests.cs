using FinPulse.Application.Abstractions.ExchangeRates;
using FinPulse.Domain.ValueObjects;
using FinPulse.Infrastructure.ExchangeRates;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.UnitTests.Infrastructure;

public sealed class SimulatedExchangeRateSourceTests
{
    private static readonly DateOnly From = new(2023, 1, 1);
    private static readonly DateOnly To = new(2026, 12, 31);

    // The class is internal; the real registration is what the API uses when Source = Simulated.
    private static IExchangeRateSource CreateSource() =>
        TestServices.Build(ratesOptions: new ExchangeRatesOptions { Source = ExchangeRateSourceKind.Simulated })
            .GetRequiredService<IExchangeRateSource>();

    private static Task<IReadOnlyList<SourceRate>> RatesAsync(CurrencyCode currency, DateOnly? from = null, DateOnly? to = null) =>
        CreateSource().GetRatesAsync(currency, from ?? From, to ?? To, CancellationToken.None);

    [Fact]
    public void Simulated_setting_registers_the_simulation_named_Simulasyon()
    {
        Assert.Equal("Simülasyon", CreateSource().Name);
    }

    [Theory]
    [InlineData(CurrencyCode.USD)]
    [InlineData(CurrencyCode.EUR)]
    public async Task Same_range_gives_identical_rates_across_instances(CurrencyCode currency)
    {
        var first = await RatesAsync(currency);
        var second = await RatesAsync(currency);

        Assert.Equal(first, second);
    }

    [Fact]
    public async Task A_sub_range_matches_the_same_days_of_a_longer_range()
    {
        var all = await RatesAsync(CurrencyCode.USD);
        var part = await RatesAsync(CurrencyCode.USD, new DateOnly(2025, 3, 1), new DateOnly(2025, 3, 31));

        Assert.Equal(all.Where(r => r.Date.Year == 2025 && r.Date.Month == 3), part);
    }

    [Theory]
    [InlineData(CurrencyCode.USD)]
    [InlineData(CurrencyCode.EUR)]
    public async Task No_rate_is_published_on_weekends(CurrencyCode currency)
    {
        var rates = await RatesAsync(currency);

        Assert.DoesNotContain(rates, r => r.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday);
    }

    [Fact]
    public async Task Every_weekday_of_the_range_has_exactly_one_rate()
    {
        var rates = await RatesAsync(CurrencyCode.USD, new DateOnly(2026, 11, 2), new DateOnly(2026, 11, 15));

        Assert.Equal(10, rates.Count);
        Assert.Equal(rates.Count, rates.Select(r => r.Date).Distinct().Count());
    }

    [Theory]
    [InlineData(CurrencyCode.USD)]
    [InlineData(CurrencyCode.EUR)]
    public async Task Selling_is_above_buying_and_both_are_positive(CurrencyCode currency)
    {
        var rates = await RatesAsync(currency);

        Assert.All(rates, r =>
        {
            Assert.True(r.BuyingRate > 0, $"{r.Date}: buying {r.BuyingRate}");
            Assert.True(r.SellingRate > r.BuyingRate, $"{r.Date}: selling {r.SellingRate} <= buying {r.BuyingRate}");
        });
    }

    [Theory]
    [InlineData(CurrencyCode.USD, 15, 60)]
    [InlineData(CurrencyCode.EUR, 17, 70)]
    public async Task Rates_stay_in_a_plausible_range(CurrencyCode currency, double min, double max)
    {
        var rates = await RatesAsync(currency);

        Assert.All(rates, r => Assert.InRange((double)r.BuyingRate, min, max));
    }

    [Fact]
    public async Task Eur_trades_above_usd_within_a_realistic_band()
    {
        var usd = (await RatesAsync(CurrencyCode.USD)).ToDictionary(r => r.Date);
        var eur = await RatesAsync(CurrencyCode.EUR);

        Assert.All(eur, r => Assert.InRange((double)(r.BuyingRate / usd[r.Date].BuyingRate), 1.0, 1.16));
    }

    [Fact]
    public async Task Day_to_day_moves_stay_small()
    {
        var rates = await RatesAsync(CurrencyCode.USD);

        // Noise is +-0.4% plus drift, so consecutive published days never differ by more than about 1%.
        foreach (var (previous, next) in rates.Zip(rates.Skip(1)))
            Assert.InRange((double)(next.BuyingRate / previous.BuyingRate), 0.99, 1.01);
    }

    [Fact]
    public async Task Try_is_rejected()
    {
        await Assert.ThrowsAsync<ArgumentException>(() => RatesAsync(CurrencyCode.TRY));
    }
}
