using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Budgets.DeleteBudget;

public sealed record DeleteBudgetCommand(Guid Id) : ICommand<bool>;
