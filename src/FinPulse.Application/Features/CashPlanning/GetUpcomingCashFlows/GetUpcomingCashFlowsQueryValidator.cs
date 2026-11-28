using FinPulse.Application.Common;
using FluentValidation;

namespace FinPulse.Application.Features.CashPlanning.GetUpcomingCashFlows;

internal sealed class GetUpcomingCashFlowsQueryValidator : AbstractValidator<GetUpcomingCashFlowsQuery>
{
    public GetUpcomingCashFlowsQueryValidator()
    {
        RuleFor(x => x.From).Must(date => PlausibleDates.Contains(date!.Value)).When(x => x.From is not null)
            .WithMessage(PlausibleDates.Message).WithName("Başlangıç tarihi");
        RuleFor(x => x.To).Must(date => PlausibleDates.Contains(date!.Value)).When(x => x.To is not null)
            .WithMessage(PlausibleDates.Message).WithName("Bitiş tarihi");

        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From)
            .When(x => x.From is not null && x.To is not null)
            .WithMessage("Bitiş tarihi başlangıç tarihinden önce olamaz.").WithName("Bitiş tarihi");

        // Weekly items over a long window multiply fast; one year is plenty for planning and bounds the work.
        RuleFor(x => x)
            .Must(x => x.From is null || x.To is null || x.To.Value.DayNumber - x.From.Value.DayNumber <= GetUpcomingCashFlowsQuery.MaxDays)
            .WithMessage("Tarih aralığı en fazla 366 gün olabilir.").WithName("Tarih aralığı");
    }
}
