using FinPulse.Domain.ValueObjects;
using FluentValidation;

namespace FinPulse.Application.Features.ExchangeRates.GetRateOnOrBefore;

internal sealed class GetRateOnOrBeforeQueryValidator : AbstractValidator<GetRateOnOrBeforeQuery>
{
    public GetRateOnOrBeforeQueryValidator()
    {
        RuleFor(x => x.Currency).IsInEnum().NotEqual(CurrencyCode.TRY)
            .WithMessage("Kur yalnızca döviz birimleri için sorgulanabilir.").WithName("Para birimi");
    }
}
