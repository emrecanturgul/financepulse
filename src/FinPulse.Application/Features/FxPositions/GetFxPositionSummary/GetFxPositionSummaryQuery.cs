using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.FxPositions.GetFxPositionSummary;

public sealed record GetFxPositionSummaryQuery : IQuery<FxPositionSummaryResponse>;
