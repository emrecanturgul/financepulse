using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.ExchangeRates.GetCurrentExchangeRates;

// Latest known rate of each foreign currency; a currency with no data yet is simply missing from the list.
public sealed record GetCurrentExchangeRatesQuery : IQuery<IReadOnlyList<ExchangeRateResponse>>;
