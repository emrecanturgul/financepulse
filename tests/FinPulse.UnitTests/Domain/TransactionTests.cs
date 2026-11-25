using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.UnitTests.Domain;

public sealed class TransactionTests
{
    private static readonly DateTimeOffset UtcNow = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly Today = new(2026, 11, 25);

    private readonly Category _category = new(Guid.NewGuid(), "Hammadde", CategoryType.Expense);

    [Fact]
    public void Company_and_category_come_from_the_category()
    {
        var transaction = new Transaction(_category, Today, new Money(100m, CurrencyCode.TRY), null, null, UtcNow);

        Assert.Equal(_category.CompanyId, transaction.CompanyId);
        Assert.Equal(_category.Id, transaction.CategoryId);
    }

    [Fact]
    public void Try_transaction_keeps_its_amount_as_try_value()
    {
        var transaction = new Transaction(_category, Today, new Money(250.40m, CurrencyCode.TRY), null, null, UtcNow);

        Assert.Equal(250.40m, transaction.AmountTry);
        Assert.Null(transaction.ExchangeRateUsed);
    }

    [Fact]
    public void Try_transaction_with_exchange_rate_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new Transaction(_category, Today, new Money(10m, CurrencyCode.TRY), 1m, null, UtcNow));
    }

    [Fact]
    public void Foreign_amount_is_converted_and_rounded_away_from_zero()
    {
        // 1.125 rounds to 1.13 only with AwayFromZero; the default banker's rounding would give 1.12.
        var transaction = new Transaction(_category, Today, new Money(1.125m, CurrencyCode.USD), 1m, null, UtcNow);

        Assert.Equal(1.13m, transaction.AmountTry);
    }

    [Fact]
    public void Foreign_amount_uses_the_given_rate()
    {
        var transaction = new Transaction(_category, Today, new Money(100m, CurrencyCode.EUR), 36.123456m, null, UtcNow);

        Assert.Equal(3612.35m, transaction.AmountTry);
        Assert.Equal(36.123456m, transaction.ExchangeRateUsed);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Foreign_transaction_without_positive_rate_is_rejected(int? rate)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Transaction(_category, Today, new Money(10m, CurrencyCode.USD), rate, null, UtcNow));
    }

    [Fact]
    public void Zero_amount_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            new Transaction(_category, Today, Money.Zero(CurrencyCode.TRY), null, null, UtcNow));
    }

    [Fact]
    public void Default_date_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new Transaction(_category, default, new Money(1m, CurrencyCode.TRY), null, null, UtcNow));
    }

    [Fact]
    public void Local_creation_time_is_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            new Transaction(_category, Today, new Money(1m, CurrencyCode.TRY), null, null, UtcNow.ToOffset(TimeSpan.FromHours(3))));
    }

    [Fact]
    public void Missing_category_is_rejected()
    {
        Assert.Throws<ArgumentNullException>(() =>
            new Transaction(null!, Today, new Money(1m, CurrencyCode.TRY), null, null, UtcNow));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("   ", null)]
    [InlineData("  Kira  ", "Kira")]
    public void Description_is_trimmed_and_blank_becomes_null(string? description, string? expected)
    {
        var transaction = new Transaction(_category, Today, new Money(1m, CurrencyCode.TRY), null, description, UtcNow);

        Assert.Equal(expected, transaction.Description);
    }
}
