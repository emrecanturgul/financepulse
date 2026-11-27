using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.FxPositions.ListFxPositions;

public sealed record ListFxPositionsQuery : IQuery<IReadOnlyList<FxPositionResponse>>;
