using FinPulse.Application.Common;
using FluentValidation;

namespace FinPulse.Application.Features.Inflation.ImportCpi;

internal sealed class ImportCpiCommandValidator : AbstractValidator<ImportCpiCommand>
{
    private const int MaxSpanDays = 3660;

    public ImportCpiCommandValidator(TimeProvider timeProvider)
    {
        // The 2025=100 series starts in January 2005.
        RuleFor(x => x.From).GreaterThanOrEqualTo(new DateOnly(2005, 1, 1)).WithName("Başlangıç tarihi");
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
