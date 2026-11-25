using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.ExchangeRates.GetExchangeRates;

// Returns only published days, ordered by date; gaps are left to the caller (see ExchangeRateLookup).
public sealed record GetExchangeRatesQuery(CurrencyCode Currency, DateOnly From, DateOnly To)
    : IQuery<IReadOnlyList<ExchangeRateResponse>>;
