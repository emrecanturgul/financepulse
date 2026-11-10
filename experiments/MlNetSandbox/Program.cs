using System.Globalization;
using Microsoft.ML;
using Microsoft.ML.Transforms.TimeSeries;

var mlContext = new MLContext(seed: 0);

string csvPath = Path.Combine(FindRepoRoot(), "ml-python", "data", "54datasets3.csv");

IDataView data = mlContext.Data.LoadFromTextFile<CashFlowRow>(
    csvPath, hasHeader: true, separatorChar: ',');

var allRows = mlContext.Data.CreateEnumerable<CashFlowRow>(data, reuseRowObject: false).ToList();
Console.WriteLine($"Total rows: {allRows.Count}");
Console.WriteLine($"Companies: {allRows.Select(r => r.Company).Distinct().Count()}");
Console.WriteLine();

const int testSize = 60;
const int minTrainSize = 120;            // SSA needs enough history to fill several windows
int[] comparisonSet = [24, 51, 52, 34];  // chosen for the Prophet comparison (docs/veri-seti-adaylari.md)

Console.WriteLine($"{"Company",8}{"Days",7}{"SSA MAE",10}{"Base MAE",10}  Winner");

int evaluated = 0, ssaWins = 0;

foreach (var group in allRows.Where(r => r.Holiday == 0).GroupBy(r => (int)r.Company).OrderBy(g => g.Key))
{
    // ISO dates (yyyy-MM-dd) sort correctly as plain text
    var series = group.OrderBy(r => r.Date, StringComparer.Ordinal).ToList();
    string mark = comparisonSet.Contains(group.Key) ? "*" : " ";

    if (series.Count < testSize + minTrainSize)
    {
        Console.WriteLine($"{group.Key,7}{mark}{series.Count,7}  skipped: too short");
        continue;
    }

    var (ssaMae, baselineMae) = Evaluate(mlContext, series, testSize);
    bool ssaWon = ssaMae < baselineMae;

    evaluated++;
    if (ssaWon) ssaWins++;

    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
        $"{group.Key,7}{mark}{series.Count,7}{ssaMae,10:F2}{baselineMae,10:F2}  {(ssaWon ? "SSA" : "baseline")}"));
}

Console.WriteLine();
Console.WriteLine($"SSA beat the baseline in {ssaWins} of {evaluated} companies. (* = comparison set)");

// Time-based split, SSA forecast, MAE vs training-mean baseline
static (double SsaMae, double BaselineMae) Evaluate(MLContext mlContext, List<CashFlowRow> series, int testSize)
{
    // Shuffling would leak the future into training
    var train = series.SkipLast(testSize).ToList();
    var test = series.TakeLast(testSize).ToList();

    var pipeline = mlContext.Forecasting.ForecastBySsa(
        outputColumnName: nameof(NetCFForecast.Forecast),
        inputColumnName: nameof(CashFlowRow.NetCF),
        windowSize: 20,         // ~1 month of business days: weekly cycle + month-start/end payments
        seriesLength: 60,
        trainSize: train.Count,
        horizon: testSize,
        confidenceLevel: 0.95f,
        confidenceLowerBoundColumn: nameof(NetCFForecast.LowerBound),
        confidenceUpperBoundColumn: nameof(NetCFForecast.UpperBound));

    var model = pipeline.Fit(mlContext.Data.LoadFromEnumerable(train));
    var engine = model.CreateTimeSeriesEngine<CashFlowRow, NetCFForecast>(mlContext);
    NetCFForecast forecast = engine.Predict();

    // Mean comes from train only, otherwise the baseline would see the future
    float trainMean = train.Average(r => r.NetCF);

    double ssaMae = test.Select((row, i) => Math.Abs(row.NetCF - forecast.Forecast[i])).Average();
    double baselineMae = test.Average(row => Math.Abs(row.NetCF - trainMean));
    return (ssaMae, baselineMae);
}

// Exe runs from bin/Debug/net10.0, so walk up until we hit the repo root
static string FindRepoRoot()
{
    var dir = new DirectoryInfo(AppContext.BaseDirectory);
    while (dir != null && !Path.Exists(Path.Combine(dir.FullName, ".git")))
        dir = dir.Parent;
    return dir?.FullName ?? throw new DirectoryNotFoundException("Repo root (.git) not found.");
}
