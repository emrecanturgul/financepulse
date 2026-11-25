using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.UnitTests.Domain;

public sealed class ExchangeRateTests
{
    private static readonly DateOnly Date = new(2026, 11, 25);

    [Fact]
    public void Valid_rate_keeps_its_values()
    {
        var rate = new ExchangeRate(CurrencyCode.USD, Date, 34.50m, 34.60m, "  TCMB EVDS ");

        Assert.Equal(CurrencyCode.USD, rate.Currency);
        Assert.Equal(34.50m, rate.BuyingRate);
        Assert.Equal(34.60m, rate.SellingRate);
        Assert.Equal("TCMB EVDS", rate.Source);
    }

    [Fact]
    public void Equal_buying_and_selling_rates_are_allowed()
    {
        var rate = new ExchangeRate(CurrencyCode.EUR, Date, 36m, 36m, "TCMB EVDS");

        Assert.Equal(rate.BuyingRate, rate.SellingRate);
    }

    [Fact]
    public void Try_rate_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new ExchangeRate(CurrencyCode.TRY, Date, 1m, 1m, "TCMB EVDS"));
    }

    [Fact]
    public void Undefined_currency_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExchangeRate((CurrencyCode)42, Date, 1m, 1m, "TCMB EVDS"));
    }

    [Fact]
    public void Selling_below_buying_is_rejected()
    {
        // Swapped EVDS columns would produce exactly this.
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExchangeRate(CurrencyCode.USD, Date, 34.60m, 34.50m, "TCMB EVDS"));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_buying_rate_is_rejected(int buyingRate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new ExchangeRate(CurrencyCode.USD, Date, buyingRate, 10m, "TCMB EVDS"));
    }

    [Fact]
    public void Default_date_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new ExchangeRate(CurrencyCode.USD, default, 1m, 1m, "TCMB EVDS"));
    }

    [Fact]
    public void Empty_source_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => new ExchangeRate(CurrencyCode.USD, Date, 1m, 1m, " "));
    }
}
