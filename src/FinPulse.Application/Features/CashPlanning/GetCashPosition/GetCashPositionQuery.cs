using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.CashPlanning.GetCashPosition;

public sealed record GetCashPositionQuery : IQuery<CashPositionResponse>;
