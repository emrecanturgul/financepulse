namespace FinPulse.Application.Abstractions.Inflation;

// One published month; Month is the first day of the month. Months not yet published are never returned.
public sealed record SourceCpi(DateOnly Month, decimal Value);

// Where monthly CPI comes from (TCMB EVDS today).
public interface ICpiSource
{
    // Name stored in CpiIndexValue.Source.
    string Name { get; }

    string SeriesCode { get; }

    // False when the provider cannot be called at all (for example the API key is missing); callers skip instead of failing.
    bool IsConfigured { get; }

    // Inclusive month range. Throws ExternalServiceException when the provider fails or answers with something unusable.
    Task<IReadOnlyList<SourceCpi>> GetMonthlyAsync(DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
