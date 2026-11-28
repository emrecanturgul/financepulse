using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Application.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Invoices.PayInvoice;

internal sealed class PayInvoiceCommandHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<PayInvoiceCommand, InvoiceResponse>
{
    public async Task<InvoiceResponse> Handle(PayInvoiceCommand request, CancellationToken cancellationToken)
    {
        var invoice = await db.Invoices
            .SingleOrDefaultAsync(i => i.Id == request.Id && i.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Fatura bulunamadı.");

        if (invoice.PaidDate is not null)
            throw new ConflictException("Bu fatura zaten ödenmiş.");

        // Needs the stored issue date, so it cannot live in the validator; the domain would only throw a 500.
        if (request.PaidDate < invoice.IssueDate)
            throw new ValidationException([new ValidationFailure("PaidDate", "Ödeme tarihi düzenleme tarihinden önce olamaz.")]);

        invoice.MarkPaid(request.PaidDate);
        await db.SaveChangesAsync(cancellationToken);

        var counterparty = await db.Counterparties.AsNoTracking()
            .Where(c => c.Id == invoice.CounterpartyId)
            .Select(c => new { c.Name, c.Kind })
            .SingleAsync(cancellationToken);

        var today = timeProvider.GetTurkeyToday();
        return InvoiceResponse.From(invoice, counterparty.Name, counterparty.Kind, today);
    }
}
