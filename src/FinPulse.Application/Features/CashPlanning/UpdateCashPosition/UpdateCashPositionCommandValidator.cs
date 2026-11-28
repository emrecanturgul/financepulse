using FinPulse.Application.Common;
using FluentValidation;

namespace FinPulse.Application.Features.CashPlanning.UpdateCashPosition;

internal sealed class UpdateCashPositionCommandValidator : AbstractValidator<UpdateCashPositionCommand>
{
    public UpdateCashPositionCommandValidator(TimeProvider timeProvider)
    {
        // Negative is allowed (an overdraft is a real starting point); only the precision is checked.
        RuleFor(x => x.OpeningBalance).PrecisionScale(18, 2, ignoreTrailingZeros: true).WithName("Başlangıç bakiyesi");
        RuleFor(x => x.OpeningBalanceDate)
            .NotEmpty()
            // A balance is something already seen in the bank, so it cannot be dated in the future.
            .Must(date => date <= timeProvider.GetTurkeyToday())
            .WithMessage("Bakiye tarihi gelecekte olamaz.")
            .WithName("Bakiye tarihi");
        RuleFor(x => x.MinimumCashBuffer).GreaterThanOrEqualTo(0).PrecisionScale(18, 2, ignoreTrailingZeros: true)
            .WithName("Asgari nakit tamponu");
    }
}
