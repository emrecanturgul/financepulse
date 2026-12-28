using System.Text.RegularExpressions;
using FinPulse.DemoData.Generation;

namespace FinPulse.UnitTests.DemoData;

public sealed class DemoDataDescriptionTests
{
    private static readonly Lazy<DemoDataSet> Default = new(() => new DemoDataGenerator(new DemoDataOptions()).Generate());

    private static IReadOnlyList<PlannedTransaction> Rows => Default.Value.Transactions;

    [Fact]
    public void Every_row_has_a_filled_in_description()
    {
        Assert.All(Rows, r =>
        {
            Assert.False(string.IsNullOrWhiteSpace(r.Description));
            Assert.DoesNotContain('{', r.Description);
            Assert.InRange(r.Description.Length, 3, 100);
        });
    }

    [Fact]
    public void Every_category_is_described_in_several_ways()
    {
        // One fixed sentence per category would make the classifier a lookup table.
        Assert.All(Rows.GroupBy(r => r.CategoryName), g =>
            Assert.True(g.Select(r => Regex.Replace(r.Description, @"\d+", "#")).Distinct().Count() >= 10, g.Key));
    }

    [Fact]
    public void Text_flaws_of_real_exports_are_present_but_not_dominant()
    {
        double Share(Func<string, bool> test) => Rows.Count(r => test(r.Description)) / (double)Rows.Count;

        Assert.InRange(Share(d => d.Where(char.IsLetter).All(char.IsUpper)), 0.15, 0.35);
        Assert.InRange(Share(d => d.IndexOfAny([.. "çğıöşüÇĞİÖŞÜ"]) >= 0), 0.50, 0.90);
    }

    [Fact]
    public void Category_is_learnable_from_the_text_but_not_perfectly()
    {
        // A small naive Bayes stands in for the ML.NET model of task 101a. Split by time, like the real evaluation.
        var split = Rows.Count * 8 / 10;
        var train = Rows.Take(split).ToList();
        var test = Rows.Skip(split).ToList();

        var categories = train.GroupBy(r => r.CategoryName).ToDictionary(g => g.Key, g => (
            Prior: Math.Log(g.Count() / (double)train.Count),
            Words: g.SelectMany(Words).GroupBy(w => w).ToDictionary(w => w.Key, w => w.Count()),
            Total: g.Sum(r => Words(r).Count())));
        var vocabulary = train.SelectMany(Words).Distinct().Count();

        string Predict(PlannedTransaction row) => categories.MaxBy(c => c.Value.Prior + Words(row).Sum(w =>
            Math.Log((c.Value.Words.GetValueOrDefault(w) + 1.0) / (c.Value.Total + vocabulary)))).Key;

        var accuracy = test.Count(r => Predict(r) == r.CategoryName) / (double)test.Count;
        var majority = test.Count(r => r.CategoryName == DemoCategories.Sales) / (double)test.Count;

        Assert.True(accuracy > majority + 0.20, $"accuracy {accuracy:P1}, always-sales {majority:P1}");
        Assert.InRange(accuracy, 0.80, 0.985);

        static IEnumerable<string> Words(PlannedTransaction r) =>
            Regex.Matches(r.Description.ToLowerInvariant(), @"\p{L}+").Select(m => m.Value);
    }
}
