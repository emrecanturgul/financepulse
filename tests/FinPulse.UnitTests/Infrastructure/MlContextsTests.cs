using FinPulse.Infrastructure.MachineLearning;
using Microsoft.ML;
using Microsoft.ML.Data;
using Microsoft.ML.Trainers.FastTree;
using Microsoft.ML.Transforms.TimeSeries;

namespace FinPulse.UnitTests.Infrastructure;

// Trains the two algorithms the project relies on. Both load native or generated code at run time, so a package or
// platform problem shows up here instead of in the first real forecast.
public sealed class MlContextsTests
{
    private const int Horizon = 5;

    private sealed class DayRow
    {
        public float Value { get; set; }

        [VectorType(2)]
        public float[] Features { get; set; } = [];
    }

    private sealed class SsaOutput
    {
        [VectorType(Horizon)]
        public float[] Forecast { get; set; } = [];
    }

    private sealed class ScoreOutput
    {
        public float Score { get; set; }
    }

    // A five-day week, the cycle length of business-day data, with a little fixed noise.
    private static List<DayRow> WeeklySeries()
    {
        var random = new Random(1);
        float[] week = [10, 20, 30, 20, 10];
        return Enumerable.Range(0, 200)
            .Select(i => new DayRow { Value = week[i % 5] + (float)random.NextDouble(), Features = [i % 5, i] })
            .ToList();
    }

    private static float[] ForecastWithSsa()
    {
        var ml = MlContexts.Create();
        var model = ml.Forecasting.ForecastBySsa(nameof(SsaOutput.Forecast), nameof(DayRow.Value),
                windowSize: 10, seriesLength: 50, trainSize: 200, horizon: Horizon)
            .Fit(ml.Data.LoadFromEnumerable(WeeklySeries()));
        return model.CreateTimeSeriesEngine<DayRow, SsaOutput>(ml).Predict().Forecast;
    }

    private static float[] PredictWithFastTree()
    {
        var ml = MlContexts.Create();
        var data = ml.Data.LoadFromEnumerable(WeeklySeries());
        // Sampling makes the trainer actually use the random seed.
        var model = ml.Regression.Trainers.FastTree(new FastTreeRegressionTrainer.Options
        {
            LabelColumnName = nameof(DayRow.Value),
            FeatureColumnName = nameof(DayRow.Features),
            NumberOfTrees = 20,
            FeatureFraction = 0.5,
            BaggingSize = 1,
            BaggingExampleFraction = 0.7,
        }).Fit(data);
        return ml.Data.CreateEnumerable<ScoreOutput>(model.Transform(data), reuseRowObject: false)
            .Take(5).Select(s => s.Score).ToArray();
    }

    [Fact]
    public void Ssa_learns_a_weekly_pattern()
    {
        var forecast = ForecastWithSsa();

        // The series ends on a full week, so the forecast starts at the first weekday. Noise averages 0.5.
        float[] expected = [10.5f, 20.5f, 30.5f, 20.5f, 10.5f];
        Assert.Equal(Horizon, forecast.Length);
        for (var i = 0; i < Horizon; i++)
            Assert.Equal(expected[i], forecast[i], 1.5f);
    }

    [Fact]
    public void Ssa_gives_the_same_forecast_every_time() => Assert.Equal(ForecastWithSsa(), ForecastWithSsa());

    [Fact]
    public void FastTree_gives_the_same_predictions_every_time() => Assert.Equal(PredictWithFastTree(), PredictWithFastTree());
}
