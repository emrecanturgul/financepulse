using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.CashPlanning.UpdateCashPosition;

// Always the caller's own company: there is no company id in the body.
public sealed record UpdateCashPositionCommand(decimal OpeningBalance, DateOnly OpeningBalanceDate, decimal MinimumCashBuffer)
    : ICommand<CashPositionResponse>;
