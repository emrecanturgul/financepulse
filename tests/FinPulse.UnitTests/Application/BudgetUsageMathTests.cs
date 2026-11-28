using FinPulse.Application.Features.Budgets;

namespace FinPulse.UnitTests.Application;

public sealed class BudgetUsageMathTests
{
    // Budget 1000, so spent equals the percentage times ten.
    [Theory]
    [InlineData(790, 800, 80)]      // 79 -> 80: crosses 80 (the limit itself counts as reached)
    [InlineData(800, 800, null)]    // 80 -> 80: nothing new
    [InlineData(800, 850, null)]    // already above 80: nothing new
    [InlineData(790, 1010, 100)]    // 79 -> 101: only 100, never 80 as well
    [InlineData(850, 1000, 100)]    // reaching exactly 100 counts
    [InlineData(1000, 1200, null)]  // already at or over 100: nothing new
    [InlineData(0, 100, null)]      // 10 %: far from any threshold
    [InlineData(799.99, 800, 80)]   // exact amounts: no rounding that could fire early or late
    [InlineData(799.98, 799.99, null)]
    public void Crossed_threshold_follows_before_less_than_limit_and_limit_at_most_after(double before, double after, int? expected)
    {
        Assert.Equal(expected, BudgetUsageMath.CrossedThreshold(1000m, (decimal)before, (decimal)after));
    }

    [Fact]
    public void Usage_is_rounded_to_four_decimals_away_from_zero()
    {
        Assert.Equal(0.3333m, BudgetUsageMath.Usage(1m, 3m));
        Assert.Equal(0.6667m, BudgetUsageMath.Usage(2m, 3m));
        Assert.Equal(1.01m, BudgetUsageMath.Usage(1010m, 1000m));
        Assert.Equal(0.0001m, BudgetUsageMath.Usage(0.5m, 10000m));   // 0.00005 rounds up, away from zero
    }
}
