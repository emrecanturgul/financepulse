using FinPulse.Application.Features.Forecasting;

namespace FinPulse.UnitTests.Application;

// January 2026: the 1st is a Thursday and a public holiday, so the first business day is Friday the 2nd.
public sealed class CashFlowSeriesTests
{
    private static DateOnly D(int month, int day) => new(2026, month, day);

    private static DailyCashFlow Flow(DateOnly date, decimal net) => new(date, net);

    [Fact]
    public void Series_has_one_value_per_business_day()
    {
        var series = CashFlowSeries.Build([], D(1, 1), D(1, 11));

        Assert.Equal([D(1, 2), D(1, 5), D(1, 6), D(1, 7), D(1, 8), D(1, 9)], series.Days.Select(d => d.Date));
        Assert.All(series.Days, d => Assert.Equal(0m, d.Net));
    }

    [Fact]
    public void Flows_of_the_same_day_are_netted()
    {
        var series = CashFlowSeries.Build([Flow(D(1, 5), 1_000m), Flow(D(1, 5), -250.75m)], D(1, 5), D(1, 6));

        Assert.Equal([Flow(D(1, 5), 749.25m), Flow(D(1, 6), 0m)], series.Days);
    }

    [Fact]
    public void Weekend_and_holiday_flows_move_to_the_next_business_day()
    {
        var series = CashFlowSeries.Build(
            [Flow(D(1, 1), 10m), Flow(D(1, 3), 100m), Flow(D(1, 4), 200m), Flow(D(1, 5), 1m)], D(1, 1), D(1, 5));

        Assert.Equal([Flow(D(1, 2), 10m), Flow(D(1, 5), 301m)], series.Days);
    }

    [Fact]
    public void Flows_that_belong_outside_the_period_are_left_out()
    {
        // Saturday the 10th counts on Monday the 12th, which is after the end.
        var series = CashFlowSeries.Build([Flow(D(1, 2), 5m), Flow(D(1, 10), 7m)], D(1, 5), D(1, 11));

        Assert.Equal(0m, series.Days.Sum(d => d.Net));
    }

    [Fact]
    public void Series_cannot_end_before_it_starts() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => CashFlowSeries.Build([], D(1, 2), D(1, 1)));

    [Fact]
    public void Horizons_are_cumulative_calendar_day_totals()
    {
        // 1 TRY on every calendar day: weekend and holiday amounts must survive, so each total is close to the
        // horizon itself. All three periods start on a Saturday; the horizons end on a Sunday, a Tuesday and a Thursday.
        var origin = D(1, 30);
        var flows = Enumerable.Range(0, 91).Select(i => Flow(origin.AddDays(i), 1m));
        var series = CashFlowSeries.Build(flows, origin, origin.AddDays(90));

        // The first total misses its last weekend, which is booked on the Monday after the period.
        Assert.Equal([28m, 60m, 90m], CashFlowSeries.HorizonDays.Select(h => series.TotalAfter(origin, h)!.Value));
    }

    [Fact]
    public void Total_excludes_the_origin_and_includes_the_last_day()
    {
        var series = CashFlowSeries.Build(
            [Flow(D(1, 5), 1m), Flow(D(1, 6), 10m), Flow(D(1, 7), 100m), Flow(D(1, 8), 1_000m)], D(1, 5), D(1, 9));

        Assert.Equal(110m, series.TotalAfter(D(1, 5), 2));
    }

    [Fact]
    public void Total_is_unknown_when_the_period_is_not_fully_covered()
    {
        var series = CashFlowSeries.Build([], D(1, 5), D(1, 30));

        Assert.Equal(0m, series.TotalAfter(D(1, 4), 26));
        Assert.Null(series.TotalAfter(D(1, 4), 27));
        Assert.Null(series.TotalAfter(D(1, 3), 10));
    }
}
