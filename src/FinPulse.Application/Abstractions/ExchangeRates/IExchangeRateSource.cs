using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Abstractions.ExchangeRates;

// One published day. Days without a published rate (weekends, holidays) are never returned.
public sealed record SourceRate(DateOnly Date, decimal BuyingRate, decimal SellingRate);

// Where rates come from (TCMB EVDS today). Application depends on this, not on HTTP details.
public interface IExchangeRateSource
{
    // Name stored in ExchangeRate.Source.
    string Name { get; }

    // Inclusive range. Throws ExternalServiceException when the provider fails or answers with something unusable.
    Task<IReadOnlyList<SourceRate>> GetRatesAsync(
        CurrencyCode currency, DateOnly from, DateOnly to, CancellationToken cancellationToken);
}
