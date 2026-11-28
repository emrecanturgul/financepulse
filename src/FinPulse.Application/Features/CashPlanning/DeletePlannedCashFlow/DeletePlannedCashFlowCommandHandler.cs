using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.CashPlanning.DeletePlannedCashFlow;

internal sealed class DeletePlannedCashFlowCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeletePlannedCashFlowCommand, bool>
{
    public async Task<bool> Handle(DeletePlannedCashFlowCommand request, CancellationToken cancellationToken)
    {
        var plan = await db.PlannedCashFlows
            .SingleOrDefaultAsync(p => p.Id == request.Id && p.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Planlı kalem bulunamadı.");

        db.PlannedCashFlows.Remove(plan);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
