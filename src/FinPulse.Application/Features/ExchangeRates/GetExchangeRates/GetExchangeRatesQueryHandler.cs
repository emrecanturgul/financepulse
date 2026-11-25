using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.ExchangeRates.GetExchangeRates;

internal sealed class GetExchangeRatesQueryHandler(IAppDbContext db)
    : IRequestHandler<GetExchangeRatesQuery, IReadOnlyList<ExchangeRateResponse>>
{
    public async Task<IReadOnlyList<ExchangeRateResponse>> Handle(GetExchangeRatesQuery request, CancellationToken cancellationToken) =>
        await db.ExchangeRates
            .AsNoTracking()
            .Where(rate => rate.Currency == request.Currency && rate.Date >= request.From && rate.Date <= request.To)
            .OrderBy(rate => rate.Date)
            .Select(rate => new ExchangeRateResponse(rate.Currency, rate.Date, rate.BuyingRate, rate.SellingRate, rate.Source))
            .ToListAsync(cancellationToken);
}
