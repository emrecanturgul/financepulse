using System.Globalization;
using Microsoft.ML;

// Spike detection: IID vs SSA (madde 12).
// Real data has no anomaly labels, so we inject known spikes and check how many are caught.
public static class AnomalyExperiment
{
    const double Confidence = 99;      // cash flow is heavy-tailed; 95 would alert a manager too often
    const int PValueHistory = 30;      // ~6 business weeks of history to judge "unusual"
    const int SpikesPerCompany = 5;
    const double SpikeSigma = 5;       // injected spike size, in standard deviations of the series
    const int MinLength = 200;         // room for 5 spikes kept PValueHistory apart

    public static void Run(MLContext mlContext, SortedDictionary<int, List<CashFlowRow>> seriesByCompany)
    {
        Console.WriteLine();
        Console.WriteLine($"=== Anomaly: {SpikesPerCompany} injected spikes per company ({SpikeSigma} sd), confidence {Confidence}% ===");
        Console.WriteLine($"{"Company",8}{"Days",7}{"IID found",11}{"IID other",11}{"SSA found",11}{"SSA other",11}");

        var iidTotal = new Score();
        var ssaTotal = new Score();
        int evaluated = 0;

        foreach (var (company, series) in seriesByCompany)
        {
            string mark = CashFlowData.ComparisonSet.Contains(company) ? "*" : " ";

            if (series.Count < MinLength)
            {
                Console.WriteLine($"{company,7}{mark}{series.Count,7}  skipped: too short");
                continue;
            }

            // Seed per company: same spikes on every run, different spikes per company
            var (rows, injected) = InjectSpikes(series, seed: company);

            Score iid = Evaluate(Detect(mlContext, rows, useSsa: false), injected);
            Score ssa = Evaluate(Detect(mlContext, rows, useSsa: true), injected);
            iidTotal.Add(iid);
            ssaTotal.Add(ssa);
            evaluated++;

            Console.WriteLine(
                $"{company,7}{mark}{series.Count,7}{$"{iid.Found}/{iid.Injected}",11}{iid.OtherAlerts,11}" +
                $"{$"{ssa.Found}/{ssa.Injected}",11}{ssa.OtherAlerts,11}");
        }

        Console.WriteLine();
        Console.WriteLine($"Companies evaluated: {evaluated}");
        PrintSummary("IID", iidTotal);
        PrintSummary("SSA", ssaTotal);

        PrintRealSpikes(mlContext, company: 24, seriesByCompany[24]);
    }

    static (List<CashFlowRow> Rows, HashSet<int> Positions) InjectSpikes(List<CashFlowRow> series, int seed)
    {
        float[] values = series.Select(r => r.NetCF).ToArray();
        double mean = values.Average();
        double sd = Math.Sqrt(values.Average(v => (v - mean) * (v - mean)));

        var rng = new Random(seed);
        var positions = new HashSet<int>();
        while (positions.Count < SpikesPerCompany)
        {
            // Skip the warm-up and keep spikes apart so one spike can't mask the next
            int p = rng.Next(PValueHistory, values.Length);
            if (positions.All(q => Math.Abs(q - p) > PValueHistory))
                positions.Add(p);
        }

        foreach (int p in positions)
        {
            int sign = rng.Next(2) == 0 ? -1 : 1;   // both surprise inflows and outflows
            values[p] += (float)(sign * SpikeSigma * sd);
        }

        var rows = series.Select((r, i) => new CashFlowRow { Date = r.Date, NetCF = values[i] }).ToList();
        return (rows, positions);
    }

    static SpikePrediction[] Detect(MLContext mlContext, List<CashFlowRow> rows, bool useSsa)
    {
        IDataView data = mlContext.Data.LoadFromEnumerable(rows);

        // IID: judges each day only against recent history.
        // SSA: first removes the weekly pattern (5 business days), then judges what is left.
        IEstimator<ITransformer> detector = useSsa
            ? mlContext.Transforms.DetectSpikeBySsa(
                outputColumnName: nameof(SpikePrediction.Prediction),
                inputColumnName: nameof(CashFlowRow.NetCF),
                confidence: Confidence,
                pvalueHistoryLength: PValueHistory,
                trainingWindowSize: 60,
                seasonalityWindowSize: 5)
            : mlContext.Transforms.DetectIidSpike(
                outputColumnName: nameof(SpikePrediction.Prediction),
                inputColumnName: nameof(CashFlowRow.NetCF),
                confidence: Confidence,
                pvalueHistoryLength: PValueHistory);

        IDataView result = detector.Fit(data).Transform(data);
        return mlContext.Data.CreateEnumerable<SpikePrediction>(result, reuseRowObject: false).ToArray();
    }

    static Score Evaluate(SpikePrediction[] predictions, HashSet<int> injected)
    {
        var alerts = Enumerable.Range(0, predictions.Length).Where(i => IsAlert(predictions[i])).ToHashSet();
        int found = injected.Count(alerts.Contains);

        return new Score
        {
            Injected = injected.Count,
            Found = found,
            OtherAlerts = alerts.Count - found,
            Days = predictions.Length
        };
    }

    static bool IsAlert(SpikePrediction p) => p.Prediction[0] == 1;

    static void PrintSummary(string name, Score s)
    {
        // "Other" alerts are not necessarily wrong: real data has its own unlabeled spikes
        double recall = 100.0 * s.Found / s.Injected;
        double otherPer100 = 100.0 * s.OtherAlerts / (s.Days - s.Injected);

        Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
            $"{name}: caught {s.Found}/{s.Injected} injected spikes ({recall:F1}%), " +
            $"plus {s.OtherAlerts} other alerts ({otherPer100:F2} per 100 days)"));
    }

    static void PrintRealSpikes(MLContext mlContext, int company, List<CashFlowRow> series)
    {
        var predictions = Detect(mlContext, series, useSsa: false);

        Console.WriteLine();
        Console.WriteLine($"=== Company {company}, real data (no injection): IID spikes ===");
        Console.WriteLine($"{"Date",-12}{"NetCF",10}{"p-value",10}");

        for (int i = 0; i < series.Count; i++)
        {
            if (!IsAlert(predictions[i])) continue;
            Console.WriteLine(string.Create(CultureInfo.InvariantCulture,
                $"{series[i].Date,-12}{series[i].NetCF,10:F2}{predictions[i].Prediction[2],10:F4}"));
        }
    }

    sealed class Score
    {
        public int Injected, Found, OtherAlerts, Days;

        public void Add(Score other)
        {
            Injected += other.Injected;
            Found += other.Found;
            OtherAlerts += other.OtherAlerts;
            Days += other.Days;
        }
    }
}
