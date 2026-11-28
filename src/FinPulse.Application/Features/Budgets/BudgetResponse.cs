using FinPulse.Domain.Entities;

namespace FinPulse.Application.Features.Budgets;

public sealed record BudgetResponse(Guid Id, Guid CategoryId, string CategoryName, string Month, decimal Amount)
{
    public static BudgetResponse From(Budget budget, string categoryName) =>
        new(budget.Id, budget.CategoryId, categoryName, MonthText.Format(budget.Month), budget.Amount);
}
