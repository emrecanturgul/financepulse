using FinPulse.Domain.Entities;

namespace FinPulse.UnitTests.Domain;

public sealed class CpiIndexValueTests
{
    private static readonly DateTimeOffset Now = new(2026, 11, 28, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Valid_value_is_stored_as_given()
    {
        var value = new CpiIndexValue(" TP.X ", new DateOnly(2026, 10, 1), 123.45m, "TCMB EVDS", Now);

        Assert.Equal("TP.X", value.SeriesCode);
        Assert.Equal(new DateOnly(2026, 10, 1), value.Month);
        Assert.Equal(123.45m, value.Value);
        Assert.Equal(Now, value.FetchedAt);
    }

    [Fact]
    public void Month_must_be_the_first_day()
    {
        Assert.Throws<ArgumentException>(() => new CpiIndexValue("TP.X", new DateOnly(2026, 10, 2), 100m, "S", Now));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Value_must_be_positive(int value)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new CpiIndexValue("TP.X", new DateOnly(2026, 10, 1), value, "S", Now));
    }

    [Fact]
    public void FetchedAt_must_be_utc()
    {
        Assert.Throws<ArgumentException>(() =>
            new CpiIndexValue("TP.X", new DateOnly(2026, 10, 1), 100m, "S", new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.FromHours(3))));
    }

    [Fact]
    public void Revise_replaces_value_and_fetch_time()
    {
        var value = new CpiIndexValue("TP.X", new DateOnly(2026, 10, 1), 100m, "S", Now);

        value.Revise(101.5m, Now.AddDays(1));

        Assert.Equal(101.5m, value.Value);
        Assert.Equal(Now.AddDays(1), value.FetchedAt);
    }
}
