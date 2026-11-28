using FinPulse.Application.Common;
using FluentValidation;

namespace FinPulse.Application.Features.Reports.GetCategoryBreakdown;

internal sealed class GetCategoryBreakdownQueryValidator : AbstractValidator<GetCategoryBreakdownQuery>
{
    public GetCategoryBreakdownQueryValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.Type).IsInEnum().WithName("Tür");

        RuleFor(x => x.Valuation)
            .Must(text => ReportValuationParser.TryParse(text, out _))
            .WithMessage("Değerleme nominal ya da real olmalıdır.").WithName("Değerleme");

        // Checked on the resolved range, so a lone `from` or `to` is validated against the defaults too.
        RuleFor(x => x).Custom((query, context) =>
        {
            var today = timeProvider.GetTurkeyToday();
            var (from, to) = ReportPeriod.Resolve(query.From, query.To, today);
            if (to < from)
                context.AddFailure("To", "Bitiş tarihi başlangıç tarihinden önce olamaz.");
            else if (!ReportPeriod.IsWithinLimit(from, to))
                context.AddFailure("To", $"Tarih aralığı en fazla {ReportPeriod.MaxYears} yıl olabilir.");
        });
    }
}
