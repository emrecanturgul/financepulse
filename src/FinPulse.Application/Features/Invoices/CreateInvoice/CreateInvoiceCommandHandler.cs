using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Invoices.CreateInvoice;

internal sealed class CreateInvoiceCommandHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CreateInvoiceCommand, InvoiceResponse>
{
    public async Task<InvoiceResponse> Handle(CreateInvoiceCommand request, CancellationToken cancellationToken)
    {
        // The counterparty must belong to the caller's company; the Invoice constructor then copies its CompanyId.
        var counterparty = await db.Counterparties
            .SingleOrDefaultAsync(c => c.Id == request.CounterpartyId && c.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Cari bulunamadı.");

        var number = request.Number.Trim();

        // Friendly 409 for the normal case; the unique index (CounterpartyId, Number) still catches a simultaneous duplicate.
        if (await db.Invoices.AnyAsync(i => i.CounterpartyId == counterparty.Id && i.Number == number, cancellationToken))
            throw new ConflictException("Bu cari için aynı numaralı bir fatura zaten var.");

        var invoice = new Invoice(
            counterparty, number, new Money(request.Amount, request.Currency),
            request.IssueDate, request.DueDate, timeProvider.GetUtcNow());

        db.Invoices.Add(invoice);
        await db.SaveChangesAsync(cancellationToken);

        var today = timeProvider.GetTurkeyToday();
        return InvoiceResponse.From(invoice, counterparty.Name, counterparty.Kind, today);
    }
}
