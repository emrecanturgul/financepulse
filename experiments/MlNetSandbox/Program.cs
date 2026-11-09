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

// Upper bound is exclusive, so [24, 25) keeps only company 24 and [0, 1) only business days
IDataView company24 = mlContext.Data.FilterRowsByColumn(data, nameof(CashFlowRow.Company), lowerBound: 24, upperBound: 25);
IDataView company24BusinessDays = mlContext.Data.FilterRowsByColumn(company24, nameof(CashFlowRow.Holiday), lowerBound: 0, upperBound: 1);

var rows24 = mlContext.Data.CreateEnumerable<CashFlowRow>(company24BusinessDays, reuseRowObject: false).ToList();
Console.WriteLine($"Company 24 business days: {rows24.Count}");
Console.WriteLine($"Date range: {rows24[0].Date} -> {rows24[^1].Date}");
Console.WriteLine();

// Time-based split: shuffling would leak the future into training
const int testSize = 60;

var train = rows24.SkipLast(testSize).ToList();
var test = rows24.TakeLast(testSize).ToList();

Console.WriteLine($"Train: {train.Count} rows, {train[0].Date} -> {train[^1].Date}");
Console.WriteLine($"Test:  {test.Count} rows, {test[0].Date} -> {test[^1].Date}");
Console.WriteLine();

foreach (var row in rows24.Take(5))
    PrintRow(row);
Console.WriteLine();

IDataView trainData = mlContext.Data.LoadFromEnumerable(train);

// nameof keeps column names in sync with the classes (typos fail at compile time)
var pipeline = mlContext.Forecasting.ForecastBySsa(
    outputColumnName: nameof(NetCFForecast.Forecast),
    inputColumnName: nameof(CashFlowRow.NetCF),
    windowSize: 20,             // ~1 month of business days: weekly cycle + month-start/end payments
    seriesLength: 60,
    trainSize: train.Count,
    horizon: testSize,          // same length as test so we can compare day by day
    confidenceLevel: 0.95f,
    confidenceLowerBoundColumn: nameof(NetCFForecast.LowerBound),
    confidenceUpperBoundColumn: nameof(NetCFForecast.UpperBound));

var model = pipeline.Fit(trainData);
Console.WriteLine("SSA model trained.");
Console.WriteLine();

var engine = model.CreateTimeSeriesEngine<CashFlowRow, NetCFForecast>(mlContext);
NetCFForecast forecast = engine.Predict();

Console.WriteLine($"{"Date",-12}{"Actual",10}{"Forecast",10}{"Lower",10}{"Upper",10}");
for (int i = 0; i < test.Count; i++)
{
    Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
        $"{test[i].Date,-12}{test[i].NetCF,10:F2}{forecast.Forecast[i],10:F2}{forecast.LowerBound[i],10:F2}{forecast.UpperBound[i],10:F2}"));
}
Console.WriteLine();

// Baseline: a model is only useful if it beats "always predict the training mean"
float trainMean = train.Average(r => r.NetCF);

double ssaMae = test.Select((row, i) => Math.Abs(row.NetCF - forecast.Forecast[i])).Average();
double baselineMae = test.Average(row => Math.Abs(row.NetCF - trainMean));

Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Train mean:   {trainMean:F2}"));
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"SSA MAE:      {ssaMae:F2}"));
Console.WriteLine(string.Create(CultureInfo.InvariantCulture, $"Baseline MAE: {baselineMae:F2}"));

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
