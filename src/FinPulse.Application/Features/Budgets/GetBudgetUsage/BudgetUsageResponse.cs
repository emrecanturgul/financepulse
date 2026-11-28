namespace FinPulse.Application.Features.Budgets.GetBudgetUsage;

public sealed record BudgetUsageResponse(string Month, decimal TotalBudget, decimal TotalSpent, IReadOnlyList<BudgetUsageItem> Items);

// Usage is spent / budget (1.0 = limit reached), rounded to 4 decimals; Remaining goes negative when over budget.
public sealed record BudgetUsageItem(
    Guid BudgetId, Guid CategoryId, string CategoryName, decimal Budget, decimal Spent, decimal Remaining, decimal Usage);
