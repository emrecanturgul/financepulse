using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.FxPositions.CreateFxPosition;

internal sealed class CreateFxPositionCommandHandler(
    IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider, FxPositionReader reader)
    : IRequestHandler<CreateFxPositionCommand, FxPositionResponse>
{
    public async Task<FxPositionResponse> Handle(CreateFxPositionCommand request, CancellationToken cancellationToken)
    {
        var position = new FxPosition(
            currentUser.CompanyId,
            request.Kind,
            new Money(request.Amount, request.Currency),
            request.Counterparty,
            request.DueDate,
            timeProvider.GetUtcNow());

        db.FxPositions.Add(position);
        await db.SaveChangesAsync(cancellationToken);

        return await reader.ValueAsync(position, cancellationToken);
    }
}
