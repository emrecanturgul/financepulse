using FinPulse.Domain.ValueObjects;
using FluentValidation;

namespace FinPulse.Application.Features.FxPositions.CreateFxPosition;

internal sealed class CreateFxPositionCommandValidator : AbstractValidator<CreateFxPositionCommand>
{
    public CreateFxPositionCommandValidator()
    {
        RuleFor(x => x.Kind).IsInEnum().WithName("Tür");

        RuleFor(x => x.Amount).GreaterThan(0).WithName("Tutar")
            // Upper bound keeps amount x rate inside the decimal columns.
            .LessThanOrEqualTo(1_000_000_000_000m)
            .Must(amount => decimal.Round(amount, 2) == amount).WithMessage("'Tutar' en fazla 2 ondalık basamak içerebilir.");

        // TRY carries no FX risk, so only foreign currencies are accepted.
        RuleFor(x => x.Currency)
            .Must(c => c is CurrencyCode.USD or CurrencyCode.EUR)
            .WithMessage("'Para birimi' USD ya da EUR olmalıdır.");

        RuleFor(x => x.Counterparty).MaximumLength(200).WithName("Karşı taraf");
    }
}
