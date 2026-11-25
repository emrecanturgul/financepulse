namespace FinPulse.Infrastructure.ExchangeRates;

// Bound from the "Evds" configuration section. ApiKey comes from user-secrets, never from appsettings.
public sealed class EvdsOptions
{
    public const string SectionName = "Evds";

    // Trailing slash matters: relative request URLs are resolved against it.
    public string BaseUrl { get; set; } = "https://evds3.tcmb.gov.tr/igmevdsms-dis/";

    public string? ApiKey { get; set; }
}
