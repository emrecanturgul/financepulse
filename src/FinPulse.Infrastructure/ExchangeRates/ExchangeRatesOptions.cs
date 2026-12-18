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

    // Monthly CPI is always read from EVDS (there is no simulation), so these apply in every environment.
    public int CpiBackfillYears { get; set; } = 5;

    // Later runs re-import this many months: CPI is published early in the next month and can be revised.
    public int CpiRecentMonths { get; set; } = 4;

    public int CpiRefreshIntervalHours { get; set; } = 24;

    // Development demo only: every N seconds the simulated rates move a little and ratesUpdated is sent. 0 = off.
    public int DemoTickSeconds { get; set; }

    // The ticker rewrites stored rates, so only a development host may enable it.
    public void Validate() => Validate(demoTickAllowed: false);

    public void Validate(bool demoTickAllowed)
    {
        if (DemoTickSeconds is < 0 or > 3600)
            throw new InvalidOperationException("ExchangeRates:DemoTickSeconds must be between 0 and 3600.");
        if (DemoTickSeconds != 0 && !demoTickAllowed)
            throw new InvalidOperationException("ExchangeRates:DemoTickSeconds must be 0 outside the Development environment.");

        if (CpiBackfillYears is < 1 or > 10)
            throw new InvalidOperationException("ExchangeRates:CpiBackfillYears must be between 1 and 10.");
        if (CpiRecentMonths is < 1 or > 24)
            throw new InvalidOperationException("ExchangeRates:CpiRecentMonths must be between 1 and 24.");
        if (CpiRefreshIntervalHours < 1)
            throw new InvalidOperationException("ExchangeRates:CpiRefreshIntervalHours must be positive.");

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
