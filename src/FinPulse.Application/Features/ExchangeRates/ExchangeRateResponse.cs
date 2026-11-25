using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.ExchangeRates;

public sealed record ExchangeRateResponse(
    CurrencyCode Currency, DateOnly Date, decimal BuyingRate, decimal SellingRate, string Source)
{
    internal static ExchangeRateResponse From(ExchangeRate rate) =>
        new(rate.Currency, rate.Date, rate.BuyingRate, rate.SellingRate, rate.Source);
}
