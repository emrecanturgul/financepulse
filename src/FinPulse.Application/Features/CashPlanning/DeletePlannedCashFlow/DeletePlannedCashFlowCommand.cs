using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.CashPlanning.DeletePlannedCashFlow;

public sealed record DeletePlannedCashFlowCommand(Guid Id) : ICommand<bool>;
