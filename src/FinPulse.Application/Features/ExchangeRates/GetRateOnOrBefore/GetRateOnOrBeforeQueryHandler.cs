using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.ExchangeRates.GetRateOnOrBefore;

internal sealed class GetRateOnOrBeforeQueryHandler(ExchangeRateLookup lookup)
    : IRequestHandler<GetRateOnOrBeforeQuery, ExchangeRateResponse?>
{
    public async Task<ExchangeRateResponse?> Handle(GetRateOnOrBeforeQuery request, CancellationToken cancellationToken)
    {
        var rate = await lookup.FindOnOrBeforeAsync(request.Currency, request.Date, cancellationToken);
        return rate is null ? null : ExchangeRateResponse.From(rate);
    }
}
