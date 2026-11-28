using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Budgets.GetBudgetUsage;

public sealed record GetBudgetUsageQuery(string? Month) : IQuery<BudgetUsageResponse>;
