using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.FxPositions.CreateFxPosition;

// No CompanyId in the body: the position always belongs to the caller's company.
public sealed record CreateFxPositionCommand(
    FxPositionKind Kind, decimal Amount, CurrencyCode Currency, string? Counterparty, DateOnly? DueDate)
    : ICommand<FxPositionResponse>;
