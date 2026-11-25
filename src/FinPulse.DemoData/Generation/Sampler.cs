namespace FinPulse.DemoData.Generation;

// Thin wrapper over a seeded Random. The seeded System.Random algorithm is stable across runs,
// which is what makes the whole data set reproducible.
internal sealed class Sampler(Random random)
{
    public double NextDouble() => random.NextDouble();

    public int NextInt(int minInclusive, int maxExclusive) => random.Next(minInclusive, maxExclusive);

    // Box-Muller; 1 - u keeps the logarithm argument above zero.
    public double Normal()
    {
        var u1 = 1.0 - random.NextDouble();
        var u2 = random.NextDouble();
        return Math.Sqrt(-2.0 * Math.Log(u1)) * Math.Cos(2.0 * Math.PI * u2);
    }

    // Money amounts are right-skewed with a heavy tail; a log-normal gives both.
    public double LogNormal(double median, double sigma) => median * Math.Exp(sigma * Normal());

    // Knuth's method; fine because daily rates are small (below about 5).
    public int Poisson(double lambda)
    {
        var limit = Math.Exp(-lambda);
        var count = 0;
        var product = 1.0;
        do
        {
            count++;
            product *= random.NextDouble();
        } while (product > limit);

        return count - 1;
    }

    public void Shuffle<T>(IList<T> items)
    {
        for (var i = items.Count - 1; i > 0; i--)
        {
            var j = random.Next(i + 1);
            (items[i], items[j]) = (items[j], items[i]);
        }
    }
}
