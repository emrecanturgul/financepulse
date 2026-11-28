using FinPulse.Application.Features.Reports;

namespace FinPulse.UnitTests.Application;

public sealed class CpiScaleTests
{
    // Hand-checked: August 100, September 110, October 125 (the base month), so money is expressed in October prices.
    private static CpiScale Scale() => new(new Dictionary<DateOnly, decimal>
    {
        [new DateOnly(2026, 8, 1)] = 100m,
        [new DateOnly(2026, 9, 1)] = 110m,
        [new DateOnly(2026, 10, 1)] = 125m,
    });

    [Fact]
    public void Base_month_is_the_latest_month_with_a_value()
    {
        var scale = Scale();

        Assert.Equal(new DateOnly(2026, 10, 1), scale.BaseMonth);
        Assert.Equal("2026-10", scale.BaseMonthText);
    }

    [Fact]
    public void Factor_is_base_cpi_divided_by_the_cpi_of_the_month_of_the_date()
    {
        var scale = Scale();

        // 125 / 100, whatever day of the month the date is.
        Assert.Equal(1.25m, scale.FactorFor(new DateOnly(2026, 8, 1)));
        Assert.Equal(1.25m, scale.FactorFor(new DateOnly(2026, 8, 31)));
        Assert.Equal(125m / 110m, scale.FactorFor(new DateOnly(2026, 9, 15)));
        Assert.Equal(1m, scale.FactorFor(new DateOnly(2026, 10, 20)));
    }

    [Fact]
    public void Months_after_the_base_month_use_the_latest_value()
    {
        var scale = Scale();

        Assert.Equal(1m, scale.FactorFor(new DateOnly(2026, 11, 5)));
        Assert.Equal(1m, scale.FactorFor(new DateOnly(2027, 3, 1)));
    }

    [Fact]
    public void A_gap_inside_the_history_uses_the_nearest_earlier_month()
    {
        var scale = new CpiScale(new Dictionary<DateOnly, decimal>
        {
            [new DateOnly(2026, 8, 1)] = 100m,
            [new DateOnly(2026, 10, 1)] = 125m,
        });

        Assert.Equal(1.25m, scale.FactorFor(new DateOnly(2026, 9, 10)));
    }

    [Fact]
    public void Before_the_first_value_the_first_value_is_used()
    {
        Assert.Equal(1.25m, Scale().FactorFor(new DateOnly(2026, 3, 10)));
    }

    [Fact]
    public void Months_without_an_own_value_are_listed_for_the_requested_range()
    {
        var months = Scale().MonthsWithoutOwnValue(new DateOnly(2026, 7, 20), new DateOnly(2026, 12, 3));

        Assert.Equal(["2026-07", "2026-11", "2026-12"], months);
    }

    [Fact]
    public void Range_fully_covered_by_cpi_has_no_missing_months()
    {
        Assert.Empty(Scale().MonthsWithoutOwnValue(new DateOnly(2026, 8, 1), new DateOnly(2026, 10, 31)));
    }

    [Fact]
    public void Rounding_once_on_the_sum_differs_from_rounding_every_row()
    {
        var scale = Scale();
        var september = new DateOnly(2026, 9, 5);

        // Three 10.00 TRY rows: 3 * 10 * 125 / 110 = 34.0909... -> 34.09, while 3 * round(11.3636) would give 34.08.
        var sumThenRound = CpiScale.Round(3 * 10m * scale.FactorFor(september));
        var roundEachRow = 3 * CpiScale.Round(10m * scale.FactorFor(september));

        Assert.Equal(34.09m, sumThenRound);
        Assert.Equal(34.08m, roundEachRow);
    }

    [Theory]
    [InlineData(0.125, 0.13)]
    [InlineData(-0.125, -0.13)]
    [InlineData(2.675, 2.68)]
    [InlineData(1250.004, 1250.00)]
    public void Rounding_is_two_decimals_away_from_zero(double input, double expected)
    {
        Assert.Equal((decimal)expected, CpiScale.Round((decimal)input));
    }

    [Fact]
    public void Keys_are_normalized_to_the_first_day_of_the_month()
    {
        var scale = new CpiScale(new Dictionary<DateOnly, decimal> { [new DateOnly(2026, 8, 17)] = 100m, [new DateOnly(2026, 10, 3)] = 125m });

        Assert.True(scale.HasOwnValue(new DateOnly(2026, 8, 1)));
        Assert.Equal(new DateOnly(2026, 10, 1), scale.BaseMonth);
    }

    [Fact]
    public void Empty_or_non_positive_values_are_rejected()
    {
        Assert.Throws<ArgumentException>(() => new CpiScale(new Dictionary<DateOnly, decimal>()));
        Assert.Throws<ArgumentException>(() => new CpiScale(new Dictionary<DateOnly, decimal> { [new DateOnly(2026, 8, 1)] = 0m }));
    }

    [Theory]
    [InlineData(null, true, ReportValuation.Nominal)]
    [InlineData("nominal", true, ReportValuation.Nominal)]
    [InlineData("REAL", true, ReportValuation.Real)]
    [InlineData("Real", true, ReportValuation.Real)]
    [InlineData("2", false, ReportValuation.Real)]
    [InlineData("reel", false, ReportValuation.Nominal)]
    [InlineData("", false, ReportValuation.Nominal)]
    public void Valuation_text_is_parsed_case_insensitively_and_numbers_are_rejected(string? text, bool ok, ReportValuation expectedWhenOk)
    {
        var parsed = ReportValuationParser.TryParse(text, out var valuation);

        Assert.Equal(ok, parsed);
        if (ok)
            Assert.Equal(expectedWhenOk, valuation);
    }
}
