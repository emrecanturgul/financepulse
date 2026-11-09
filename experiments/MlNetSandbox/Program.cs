using System.Globalization;
using Microsoft.ML;

var mlContext = new MLContext(seed: 0);

string csvPath = Path.Combine(FindRepoRoot(), "ml-python", "data", "54datasets3.csv");

IDataView data = mlContext.Data.LoadFromTextFile<CashFlowRow>(
    csvPath, hasHeader: true, separatorChar: ',');

var allRows = mlContext.Data.CreateEnumerable<CashFlowRow>(data, reuseRowObject: false).ToList();
Console.WriteLine($"Total rows: {allRows.Count}");
Console.WriteLine($"Companies: {allRows.Select(r => r.Company).Distinct().Count()}");

// Upper bound is exclusive, so [24, 25) keeps only company 24 and [0, 1) only business days
IDataView company24 = mlContext.Data.FilterRowsByColumn(data, nameof(CashFlowRow.Company), lowerBound: 24, upperBound: 25);
IDataView company24BusinessDays = mlContext.Data.FilterRowsByColumn(company24, nameof(CashFlowRow.Holiday), lowerBound: 0, upperBound: 1);

var rows24 = mlContext.Data.CreateEnumerable<CashFlowRow>(company24BusinessDays, reuseRowObject: false).ToList();
Console.WriteLine($"Company 24 business days: {rows24.Count}");
Console.WriteLine($"Date range: {rows24[0].Date} -> {rows24[^1].Date}");
Console.WriteLine();

foreach (var row in rows24.Take(5))
    PrintRow(row);

static void PrintRow(CashFlowRow row) =>
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
        $"{row.Date}  company={row.Company}  netcf={row.NetCF}  holiday={row.Holiday}  dayweek={row.DayWeek}  daymonth={row.DayMonth}"));

// Exe runs from bin/Debug/net10.0, so walk up until we hit the repo root
static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir != null && !Path.Exists(Path.Combine(dir.FullName, ".git")))
        dir = dir.Parent;
    return dir?.FullName ?? throw new DirectoryNotFoundException("Repo root (.git) not found.");
}
