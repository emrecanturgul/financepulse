namespace FinPulse.Infrastructure.ExchangeRates;

// The arithmetic of one demo tick, kept separate from the timer so its bounds can be tested.
public static class DemoRateWalk
{
    // Largest move of one tick (0.3%).
    public const decimal MaxStep = 0.003m;

    // Keeps the wandering rate near where the demo started; a pure random walk would drift by double digits in a day.
    public const decimal MaxDriftFromAnchor = 0.02m;

    // unit is a random number in [-1, 1]. Buying and selling move by the same factor, so the bank spread survives.
    // The anchor is the buying rate when the walk began; the result never leaves anchor +-2%.
    public static (decimal Buying, decimal Selling) Step(decimal buying, decimal selling, decimal anchorBuying, double unit)
    {
        var clamped = Math.Clamp((decimal)unit, -1m, 1m);
        var factor = 1 + clamped * MaxStep;

        var low = anchorBuying * (1 - MaxDriftFromAnchor);
        var high = anchorBuying * (1 + MaxDriftFromAnchor);
        var newBuying = Math.Clamp(buying * factor, low, high);

        // Selling follows the actual buying move, so clamping the buying rate also clamps the selling one.
        var newSelling = selling * (newBuying / buying);

        return (Math.Round(newBuying, 4, MidpointRounding.ToEven), Math.Round(newSelling, 4, MidpointRounding.ToEven));
    }
}
