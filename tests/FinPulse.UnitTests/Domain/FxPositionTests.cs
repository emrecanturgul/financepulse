using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.UnitTests.Domain;

public sealed class FxPositionTests
{
    private static readonly DateTimeOffset UtcNow = new(2026, 11, 25, 10, 0, 0, TimeSpan.Zero);

    private static FxPosition Create(
        Guid? companyId = null,
        FxPositionKind kind = FxPositionKind.Liability,
        Money? amount = null,
        string? counterparty = null,
        DateTimeOffset? createdAt = null) =>
        new(companyId ?? Guid.NewGuid(), kind, amount ?? new Money(1000m, CurrencyCode.USD), counterparty,
            new DateOnly(2027, 1, 31), createdAt ?? UtcNow);

    [Fact]
    public void Foreign_currency_position_is_created()
    {
        var position = Create(kind: FxPositionKind.Asset, counterparty: "  Banka A  ");

        Assert.Equal(FxPositionKind.Asset, position.Kind);
        Assert.Equal("Banka A", position.Counterparty);
        Assert.Equal(new DateOnly(2027, 1, 31), position.DueDate);
    }

    [Fact]
    public void Try_position_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Create(amount: new Money(10m, CurrencyCode.TRY)));
    }

    [Fact]
    public void Zero_amount_is_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(amount: Money.Zero(CurrencyCode.EUR)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(3)]
    public void Undefined_kind_is_rejected(int kind)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Create(kind: (FxPositionKind)kind));
    }

    [Fact]
    public void Empty_company_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Create(companyId: Guid.Empty));
    }

    [Fact]
    public void Local_creation_time_is_rejected()
    {
        Assert.Throws<ArgumentException>(() => Create(createdAt: UtcNow.ToOffset(TimeSpan.FromHours(3))));
    }

    [Fact]
    public void Blank_counterparty_becomes_null()
    {
        Assert.Null(Create(counterparty: "  ").Counterparty);
    }
}
