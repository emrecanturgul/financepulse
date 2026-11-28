using FluentValidation;

namespace FinPulse.Application.Features.Budgets.UpsertBudget;

internal sealed class UpsertBudgetCommandValidator : AbstractValidator<UpsertBudgetCommand>
{
    public UpsertBudgetCommandValidator()
    {
        RuleFor(x => x.CategoryId).NotEmpty().WithName("Kategori");
        RuleFor(x => x.Month).NotEmpty().MustBeMonth().WithName("Ay");
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true).WithName("Tutar");
    }
}
