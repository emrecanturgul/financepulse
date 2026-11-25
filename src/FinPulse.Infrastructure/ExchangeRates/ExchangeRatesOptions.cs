namespace FinPulse.Infrastructure.ExchangeRates;

public enum ExchangeRateSourceKind
{
    Evds,
    Simulated
}

// Bound from the "ExchangeRates" configuration section.
public sealed class ExchangeRatesOptions
{
    public const string SectionName = "ExchangeRates";

    // Production default is the real TCMB feed; Development switches to the simulation.
    public ExchangeRateSourceKind Source { get; set; } = ExchangeRateSourceKind.Evds;

    // Off in the Testing environment so integration tests never import or poll in the background.
    public bool BackgroundRefreshEnabled { get; set; } = true;

    // How much history an empty database gets on the first run.
    public int BackfillYears { get; set; } = 3;

    // Later runs re-import this many days; the import is idempotent, so overlap is harmless and catches late publications.
    public int RecentDays { get; set; } = 5;

    public int RefreshIntervalMinutes { get; set; } = 60;

    // Longer than the refresh interval, so one missed refresh does not empty the cache.
    public int CacheTtlMinutes { get; set; } = 120;

    public void Validate()
    {
        if (!Enum.IsDefined(Source))
            throw new InvalidOperationException("ExchangeRates:Source must be Evds or Simulated.");
        if (BackfillYears is < 1 or > 10)
            throw new InvalidOperationException("ExchangeRates:BackfillYears must be between 1 and 10.");
        if (RecentDays is < 1 or > 30)
            throw new InvalidOperationException("ExchangeRates:RecentDays must be between 1 and 30.");
        if (RefreshIntervalMinutes < 1)
            throw new InvalidOperationException("ExchangeRates:RefreshIntervalMinutes must be positive.");
        if (CacheTtlMinutes <= RefreshIntervalMinutes)
            throw new InvalidOperationException("ExchangeRates:CacheTtlMinutes must be greater than RefreshIntervalMinutes.");
    }
}
