using Microsoft.ML;

namespace FinPulse.Infrastructure.MachineLearning;

// The only place that creates an MLContext, so no model is ever trained with a random seed by accident.
public static class MlContexts
{
    // Fixed so that the figures in the report can be reproduced.
    public const int Seed = 20260101;

    // One context per training run, not a shared singleton: a shared one advances its random state with every use,
    // so a result would depend on what was trained before it.
    public static MLContext Create() => new(Seed);
}
