using System.Globalization;
using Microsoft.ML;
using Microsoft.ML.Transforms.TimeSeries;

// SSA forecast vs training-mean baseline on every company (madde 11)
public static class ForecastExperiment
{
    const int TestSize = 60;
    const int MinTrainSize = 120;   // SSA needs enough history to fill several windows

    public static void Run(MLContext mlContext, SortedDictionary<int, List<CashFlowRow>> seriesByCompany)
    {
        Console.WriteLine();
        Console.WriteLine("=== Forecast: SSA vs training-mean baseline (MAE, last 60 business days) ===");
        Console.WriteLine($"{"Company",8}{"Days",7}{"SSA MAE",10}{"Base MAE",10}  Winner");

        int evaluated = 0, ssaWins = 0;

        foreach (var (company, series) in seriesByCompany)
        {
            string mark = CashFlowData.ComparisonSet.Contains(company) ? "*" : " ";

            if (series.Count < TestSize + MinTrainSize)
            {
                Console.WriteLine($"{company,7}{mark}{series.Count,7}  skipped: too short");
                continue;
            }

            var (ssaMae, baselineMae) = Evaluate(mlContext, series);
            bool ssaWon = ssaMae < baselineMae;

            evaluated++;
            if (ssaWon) ssaWins++;

            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{company,7}{mark}{series.Count,7}{ssaMae,10:F2}{baselineMae,10:F2}  {(ssaWon ? "SSA" : "baseline")}"));
        }

        Console.WriteLine();
        Console.WriteLine($"SSA beat the baseline in {ssaWins} of {evaluated} companies. (* = example companies)");
    }

    static (double SsaMae, double BaselineMae) Evaluate(MLContext mlContext, List<CashFlowRow> series)
    {
        // Shuffling would leak the future into training
        var train = series.SkipLast(TestSize).ToList();
        var test = series.TakeLast(TestSize).ToList();

        var pipeline = mlContext.Forecasting.ForecastBySsa(
            outputColumnName: nameof(NetCFForecast.Forecast),
            inputColumnName: nameof(CashFlowRow.NetCF),
            windowSize: 20,         // ~1 month of business days: weekly cycle + month-start/end payments
            seriesLength: 60,
            trainSize: train.Count,
            horizon: TestSize,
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
}
