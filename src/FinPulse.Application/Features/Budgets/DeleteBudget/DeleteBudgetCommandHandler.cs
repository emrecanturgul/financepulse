using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Budgets.DeleteBudget;

internal sealed class DeleteBudgetCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeleteBudgetCommand, bool>
{
    public async Task<bool> Handle(DeleteBudgetCommand request, CancellationToken cancellationToken)
    {
        var budget = await db.Budgets
            .SingleOrDefaultAsync(b => b.Id == request.Id && b.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Bütçe bulunamadı.");

        db.Budgets.Remove(budget);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
