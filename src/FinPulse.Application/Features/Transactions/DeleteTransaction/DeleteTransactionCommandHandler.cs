using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Transactions.DeleteTransaction;

internal sealed class DeleteTransactionCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeleteTransactionCommand, bool>
{
    public async Task<bool> Handle(DeleteTransactionCommand request, CancellationToken cancellationToken)
    {
        var transaction = await db.Transactions
            .SingleOrDefaultAsync(t => t.Id == request.Id && t.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("İşlem bulunamadı.");

        db.Transactions.Remove(transaction);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
