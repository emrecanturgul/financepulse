using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.FxPositions.DeleteFxPosition;

internal sealed class DeleteFxPositionCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeleteFxPositionCommand, bool>
{
    public async Task<bool> Handle(DeleteFxPositionCommand request, CancellationToken cancellationToken)
    {
        // Filtering by company makes another tenant's id indistinguishable from a missing one.
        var position = await db.FxPositions
            .SingleOrDefaultAsync(p => p.Id == request.Id && p.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Döviz pozisyonu bulunamadı.");

        db.FxPositions.Remove(position);
        await db.SaveChangesAsync(cancellationToken);

        return true;
    }
}
