using FinPulse.Domain.ValueObjects;

namespace FinPulse.UnitTests.Domain;

public sealed class MoneyTests
{
    [Fact]
    public void Negative_amount_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(-0.01m, CurrencyCode.TRY));
    }

    [Fact]
    public void Zero_amount_is_allowed()
    {
        var zero = Money.Zero(CurrencyCode.USD);

        Assert.Equal(0m, zero.Amount);
        Assert.Equal(CurrencyCode.USD, zero.Currency);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(4)]
    [InlineData(99)]
    public void Undefined_currency_is_rejected(int currency)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new Money(10m, (CurrencyCode)currency));
    }

    [Fact]
    public void Adding_same_currency_sums_amounts()
    {
        var sum = new Money(10.25m, CurrencyCode.EUR).Add(new Money(0.75m, CurrencyCode.EUR));

        Assert.Equal(new Money(11m, CurrencyCode.EUR), sum);
    }

    [Fact]
    public void Adding_different_currencies_is_rejected()
    {
        var usd = new Money(10m, CurrencyCode.USD);

        Assert.Throws<InvalidOperationException>(() => usd.Add(new Money(10m, CurrencyCode.TRY)));
    }

    [Fact]
    public void Adding_null_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() => new Money(1m, CurrencyCode.TRY).Add(null!));
    }

    [Fact]
    public void Equal_amount_and_currency_are_equal_values()
    {
        Assert.Equal(new Money(5m, CurrencyCode.TRY), new Money(5.00m, CurrencyCode.TRY));
        Assert.NotEqual(new Money(5m, CurrencyCode.TRY), new Money(5m, CurrencyCode.USD));
    }

    [Fact]
    public void ToString_uses_invariant_decimal_point()
    {
        // The test machine is Turkish; a comma here would mean the culture leaked in.
        Assert.Equal("1234.50 USD", new Money(1234.5m, CurrencyCode.USD).ToString());
    }
}
