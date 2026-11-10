using Microsoft.ML.Data;

// Spike detector output, one row per day
public class SpikePrediction
{
    // ML.NET packs three values into one column: [alert (0/1), raw score, p-value]
    [VectorType(3)]
    public double[] Prediction { get; set; } = [];
}
