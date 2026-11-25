using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.ExchangeRates.GetCurrentExchangeRates;

internal sealed class GetCurrentExchangeRatesQueryHandler(CurrentExchangeRates currentRates)
    : IRequestHandler<GetCurrentExchangeRatesQuery, IReadOnlyList<ExchangeRateResponse>>
{
    public Task<IReadOnlyList<ExchangeRateResponse>> Handle(GetCurrentExchangeRatesQuery request, CancellationToken cancellationToken) =>
        currentRates.GetAsync(cancellationToken);
}
