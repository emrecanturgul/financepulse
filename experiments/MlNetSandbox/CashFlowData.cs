using Microsoft.ML;

// Loads 54datasets3.csv and turns it into one business-day series per company
public static class CashFlowData
{
    // Example companies for detailed charts in the report (docs/veri-seti-adaylari.md)
    public static readonly int[] ComparisonSet = [24, 51, 52, 34];

    public static SortedDictionary<int, List<CashFlowRow>> LoadBusinessDaySeries(MLContext mlContext)
    {
        string csvPath = Path.Combine(FindRepoRoot(), "ml-python", "data", "54datasets3.csv");

        IDataView data = mlContext.Data.LoadFromTextFile<CashFlowRow>(
            csvPath, hasHeader: true, separatorChar: ',');

        var rows = mlContext.Data.CreateEnumerable<CashFlowRow>(data, reuseRowObject: false).ToList();
        Console.WriteLine($"Loaded {rows.Count} rows, {rows.Select(r => r.Company).Distinct().Count()} companies");

        // ISO dates (yyyy-MM-dd) sort correctly as plain text
        var series = rows
            .Where(r => r.Holiday == 0)
            .GroupBy(r => (int)r.Company)
            .ToDictionary(g => g.Key, g => g.OrderBy(r => r.Date, StringComparer.Ordinal).ToList());

        return new SortedDictionary<int, List<CashFlowRow>>(series);
    }

    // Exe runs from bin/Debug/net10.0, so walk up until we hit the repo root
    static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !Path.Exists(Path.Combine(dir.FullName, ".git")))
            dir = dir.Parent;
        return dir?.FullName ?? throw new DirectoryNotFoundException("Repo root (.git) not found.");
    }
}
