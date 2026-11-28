using FinPulse.Infrastructure.ExchangeRates;

namespace FinPulse.UnitTests.Infrastructure;

public sealed class ExchangeRatesOptionsTests
{
    [Fact]
    public void Defaults_are_valid()
    {
        new ExchangeRatesOptions().Validate();
    }

    [Theory]
    [InlineData(1, 1)]
    [InlineData(10, 30)]
    public void Boundary_values_are_valid(int backfillYears, int recentDays)
    {
        new ExchangeRatesOptions { BackfillYears = backfillYears, RecentDays = recentDays }.Validate();
    }

    [Fact]
    public void Undefined_source_is_rejected()
    {
        var options = new ExchangeRatesOptions { Source = (ExchangeRateSourceKind)42 };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-3)]
    public void Backfill_years_outside_1_to_10_are_rejected(int years)
    {
        var options = new ExchangeRatesOptions { BackfillYears = years };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(31)]
    public void Recent_days_outside_1_to_30_are_rejected(int days)
    {
        var options = new ExchangeRatesOptions { RecentDays = days };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Fact]
    public void Non_positive_refresh_interval_is_rejected()
    {
        var options = new ExchangeRatesOptions { RefreshIntervalMinutes = 0, CacheTtlMinutes = 120 };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Theory]
    [InlineData(60, 60)]
    [InlineData(60, 30)]
    public void Cache_ttl_not_longer_than_the_refresh_interval_is_rejected(int intervalMinutes, int ttlMinutes)
    {
        var options = new ExchangeRatesOptions { RefreshIntervalMinutes = intervalMinutes, CacheTtlMinutes = ttlMinutes };

        Assert.Throws<InvalidOperationException>(options.Validate);
    }

    [Fact]
    public void Invalid_options_stop_the_infrastructure_registration()
    {
        Assert.Throws<InvalidOperationException>(() =>
            TestServices.Build(ratesOptions: new ExchangeRatesOptions { RecentDays = 0 }));
    }

    [Fact]
    public void Demo_tick_defaults_to_off_and_is_valid_everywhere()
    {
        Assert.Equal(0, new ExchangeRatesOptions().DemoTickSeconds);
        new ExchangeRatesOptions().Validate(demoTickAllowed: false);
    }

    [Fact]
    public void Demo_tick_is_accepted_in_development()
    {
        new ExchangeRatesOptions { DemoTickSeconds = 15 }.Validate(demoTickAllowed: true);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(15)]
    [InlineData(3600)]
    public void Non_zero_demo_tick_is_refused_outside_development(int seconds)
    {
        var options = new ExchangeRatesOptions { DemoTickSeconds = seconds };

        Assert.Throws<InvalidOperationException>(() => options.Validate());
        Assert.Throws<InvalidOperationException>(() => options.Validate(demoTickAllowed: false));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3601)]
    public void Demo_tick_outside_0_to_3600_is_rejected_even_in_development(int seconds)
    {
        var options = new ExchangeRatesOptions { DemoTickSeconds = seconds };

        Assert.Throws<InvalidOperationException>(() => options.Validate(demoTickAllowed: true));
    }
}
