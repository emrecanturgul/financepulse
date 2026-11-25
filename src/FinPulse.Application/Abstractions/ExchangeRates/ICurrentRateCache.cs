using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Abstractions.ExchangeRates;

// Fast store for the latest rate per currency. Implementations must never throw: a broken cache only means "miss".
public interface ICurrentRateCache
{
    Task<ExchangeRateResponse?> GetAsync(CurrencyCode currency, CancellationToken cancellationToken);

    Task SetAsync(ExchangeRateResponse rate, CancellationToken cancellationToken);
}
