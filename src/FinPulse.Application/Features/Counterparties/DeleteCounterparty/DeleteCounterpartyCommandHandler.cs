using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Counterparties.DeleteCounterparty;

internal sealed class DeleteCounterpartyCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeleteCounterpartyCommand, bool>
{
    public async Task<bool> Handle(DeleteCounterpartyCommand request, CancellationToken cancellationToken)
    {
        var counterparty = await db.Counterparties
            .SingleOrDefaultAsync(c => c.Id == request.Id && c.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Cari bulunamadı.");

        // Invoice history (and the delay statistics) must not vanish with the counterparty; the Restrict foreign key would only give a 500.
        if (await db.Invoices.AnyAsync(i => i.CounterpartyId == counterparty.Id, cancellationToken))
            throw new ConflictException("Bu cariye ait fatura olduğu için silinemez.");

        db.Counterparties.Remove(counterparty);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
