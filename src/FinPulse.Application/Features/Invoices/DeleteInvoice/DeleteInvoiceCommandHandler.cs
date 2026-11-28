using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Invoices.DeleteInvoice;

internal sealed class DeleteInvoiceCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeleteInvoiceCommand, bool>
{
    public async Task<bool> Handle(DeleteInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices
            .SingleOrDefaultAsync(i => i.Id == request.Id && i.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Fatura bulunamadı.");

        db.Invoices.Remove(invoice);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
