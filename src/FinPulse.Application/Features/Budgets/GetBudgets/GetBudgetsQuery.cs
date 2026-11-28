using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Budgets.GetBudgets;

// Month is "YYYY-MM" as text, so a bad value becomes a field error from the validator instead of a binding failure.
public sealed record GetBudgetsQuery(string? Month) : IQuery<IReadOnlyList<BudgetResponse>>;
