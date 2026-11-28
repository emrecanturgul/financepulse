using FinPulse.Application.Common;
using FinPulse.Domain.Enums;
using FluentValidation;

namespace FinPulse.Application.Features.CashPlanning.CreatePlannedCashFlow;

internal sealed class CreatePlannedCashFlowCommandValidator : AbstractValidator<CreatePlannedCashFlowCommand>
{
    public CreatePlannedCashFlowCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty().WithName("Kategori");
        RuleFor(x => x.Description).NotEmpty().MaximumLength(200).WithName("Açıklama");
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true).WithName("Tutar");
        RuleFor(x => x.Currency).IsInEnum().WithName("Para birimi");
        RuleFor(x => x.Frequency).IsInEnum().WithName("Tekrar");
        RuleFor(x => x.StartDate).NotEmpty().Must(PlausibleDates.Contains).WithMessage(PlausibleDates.Message)
            .WithName("Başlangıç tarihi");
        RuleFor(x => x.EndDate).Must(date => PlausibleDates.Contains(date!.Value)).When(x => x.EndDate is not null)
            .WithMessage(PlausibleDates.Message).WithName("Bitiş tarihi");

        // The same rules the entity enforces, checked here too so the user gets a field error instead of a 500.
        RuleFor(x => x.EndDate).Null()
            .When(x => x.Frequency == RecurrenceFrequency.Once)
            .WithMessage("Tek seferlik bir kalemin bitiş tarihi olamaz.").WithName("Bitiş tarihi");
        RuleFor(x => x.EndDate).GreaterThanOrEqualTo(x => x.StartDate)
            .When(x => x.EndDate is not null)
            .WithMessage("Bitiş tarihi başlangıç tarihinden önce olamaz.").WithName("Bitiş tarihi");
    }
}
