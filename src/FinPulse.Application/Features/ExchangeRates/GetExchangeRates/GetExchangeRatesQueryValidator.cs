using FinPulse.Domain.ValueObjects;
using FluentValidation;

namespace FinPulse.Application.Features.ExchangeRates.GetExchangeRates;

internal sealed class GetExchangeRatesQueryValidator : AbstractValidator<GetExchangeRatesQuery>
{
    public GetExchangeRatesQueryValidator()
    {
        RuleFor(x => x.Currency).IsInEnum().NotEqual(CurrencyCode.TRY)
            .WithMessage("Kur yalnızca döviz birimleri için sorgulanabilir.").WithName("Para birimi");
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From)
            .WithMessage("Bitiş tarihi başlangıç tarihinden önce olamaz.").WithName("Bitiş tarihi");
        // Bounds the response size.
        RuleFor(x => x)
            .Must(x => x.To.DayNumber - x.From.DayNumber <= 3660)
            .WithMessage("Tarih aralığı en fazla 10 yıl olabilir.").WithName("Tarih aralığı");
    }
}
