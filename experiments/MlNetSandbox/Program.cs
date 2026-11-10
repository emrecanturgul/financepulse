using Microsoft.ML;

var mlContext = new MLContext(seed: 0);
var seriesByCompany = CashFlowData.LoadBusinessDaySeries(mlContext);

// dotnet run -- forecast | anomaly   (no argument runs both)
string mode = args.Length > 0 ? args[0] : "all";

if (mode is "forecast" or "all")
    ForecastExperiment.Run(mlContext, seriesByCompany);

if (mode is "anomaly" or "all")
    AnomalyExperiment.Run(mlContext, seriesByCompany);
