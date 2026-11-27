using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.FxPositions.ListFxPositions;

internal sealed class ListFxPositionsQueryHandler(FxPositionReader reader)
    : IRequestHandler<ListFxPositionsQuery, IReadOnlyList<FxPositionResponse>>
{
    public Task<IReadOnlyList<FxPositionResponse>> Handle(ListFxPositionsQuery request, CancellationToken cancellationToken) =>
        reader.ListAsync(cancellationToken);
}
