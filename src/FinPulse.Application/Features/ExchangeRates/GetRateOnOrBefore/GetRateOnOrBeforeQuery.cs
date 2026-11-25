using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.ExchangeRates.GetRateOnOrBefore;

// Null result = no rate on or before the date. The response's Date shows which day the rate really belongs to.
public sealed record GetRateOnOrBeforeQuery(CurrencyCode Currency, DateOnly Date) : IQuery<ExchangeRateResponse?>;
