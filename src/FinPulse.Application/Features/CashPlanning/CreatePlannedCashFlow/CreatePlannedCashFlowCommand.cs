using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.CashPlanning.CreatePlannedCashFlow;

public sealed record CreatePlannedCashFlowCommand(
    Guid CategoryId,
    string Description,
    decimal Amount,
    CurrencyCode Currency,
    RecurrenceFrequency Frequency,
    DateOnly StartDate,
    DateOnly? EndDate) : ICommand<PlannedCashFlowResponse>;
