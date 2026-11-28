using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Budgets.UpsertBudget;

public sealed record UpsertBudgetCommand(Guid CategoryId, string? Month, decimal Amount) : ICommand<BudgetResponse>;
