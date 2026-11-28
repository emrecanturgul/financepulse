using FinPulse.Application.Common;
using FluentValidation;

namespace FinPulse.Application.Features.ExchangeRates.ImportExchangeRates;

internal sealed class ImportExchangeRatesCommandValidator : AbstractValidator<ImportExchangeRatesCommand>
{
    // 10 years is far above the 3-5 years we need; it only stops absurd ranges.
    private const int MaxSpanDays = 3660;

    public ImportExchangeRatesCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.From).GreaterThanOrEqualTo(new DateOnly(2000, 1, 1)).WithName("Başlangıç tarihi");
        RuleFor(x => x.To)
            .GreaterThanOrEqualTo(x => x.From).WithMessage("Bitiş tarihi başlangıç tarihinden önce olamaz.")
            .Must(to => to <= timeProvider.GetTurkeyToday())
            .WithMessage("Bitiş tarihi gelecekte olamaz.")
            .WithName("Bitiş tarihi");
        RuleFor(x => x)
            .Must(x => x.To.DayNumber - x.From.DayNumber <= MaxSpanDays)
            .WithMessage("Tarih aralığı en fazla 10 yıl olabilir.")
            .WithName("Tarih aralığı");
    }
}
