// SSA output: one array per column, each of length horizon
public class NetCFForecast
{
    public float[] Forecast { get; set; } = [];

    // Confidence interval bounds, used for the forecast band in the dashboard
    public float[] LowerBound { get; set; } = [];

    public float[] UpperBound { get; set; } = [];
}
