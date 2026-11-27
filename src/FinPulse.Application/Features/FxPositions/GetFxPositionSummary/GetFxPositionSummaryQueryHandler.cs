using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.FxPositions.GetFxPositionSummary;

internal sealed class GetFxPositionSummaryQueryHandler(FxPositionReader reader)
    : IRequestHandler<GetFxPositionSummaryQuery, FxPositionSummaryResponse>
{
    public Task<FxPositionSummaryResponse> Handle(GetFxPositionSummaryQuery request, CancellationToken cancellationToken) =>
        reader.SummarizeAsync(cancellationToken);
}
