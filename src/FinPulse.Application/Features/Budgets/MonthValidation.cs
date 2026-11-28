using FinPulse.Application.Common;
using FluentValidation;

namespace FinPulse.Application.Features.Budgets;

internal static class MonthValidation
{
    // The year range keeps month math (AddMonths, the Budget invariant) away from DateOnly's edges.
    public static IRuleBuilderOptions<T, string?> MustBeMonth<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(month => MonthText.TryParse(month, out var firstDay) && PlausibleDates.Contains(firstDay))
            .WithMessage("Ay 2000 ile 2100 arasında, YYYY-AA biçiminde olmalıdır (örn. 2026-11).");
}
