using FinPulse.Infrastructure.ExchangeRates;

namespace FinPulse.UnitTests.Infrastructure;

public sealed class DemoRateWalkTests
{
    [Theory]
    [InlineData(-1.0)]
    [InlineData(-0.5)]
    [InlineData(0.0)]
    [InlineData(0.5)]
    [InlineData(1.0)]
    public void One_step_moves_at_most_0_3_percent_and_keeps_the_spread(double unit)
    {
        var (buying, selling) = DemoRateWalk.Step(40m, 40.08m, anchorBuying: 40m, unit);

        // Rounding to 4 decimals can add a hair on top of the bound.
        Assert.InRange(buying, 40m * 0.997m - 0.0001m, 40m * 1.003m + 0.0001m);
        Assert.InRange(selling / buying, 40.08m / 40m - 0.0001m, 40.08m / 40m + 0.0001m);
        Assert.True(selling >= buying);
    }

    [Fact]
    public void Out_of_range_random_input_is_clamped_to_the_step_limit()
    {
        var (buying, _) = DemoRateWalk.Step(40m, 40.08m, 40m, unit: 50.0);

        Assert.True(buying <= 40m * 1.003m + 0.0001m);
    }

    [Fact]
    public void A_long_walk_never_leaves_two_percent_around_its_anchor()
    {
        var random = new Random(12345);
        decimal buying = 40m, selling = 40.08m;

        for (var i = 0; i < 20_000; i++)
        {
            (buying, selling) = DemoRateWalk.Step(buying, selling, 40m, random.NextDouble() * 2 - 1);
            Assert.InRange(buying, 40m * 0.98m - 0.0001m, 40m * 1.02m + 0.0001m);
            Assert.True(selling >= buying);
        }
    }

    [Fact]
    public void The_walk_actually_moves()
    {
        var (buying, _) = DemoRateWalk.Step(40m, 40.08m, 40m, 0.8);

        Assert.NotEqual(40m, buying);
    }
}
