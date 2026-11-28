using FluentValidation;

namespace FinPulse.Application.Features.Budgets;

internal static class MonthValidation
{
    public static IRuleBuilderOptions<T, string?> MustBeMonth<T>(this IRuleBuilder<T, string?> rule) =>
        rule.Must(month => MonthText.TryParse(month, out _)).WithMessage("Ay YYYY-AA biçiminde olmalıdır (örn. 2026-11).");
}
