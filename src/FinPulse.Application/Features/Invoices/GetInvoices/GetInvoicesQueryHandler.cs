using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Invoices.GetInvoices;

internal sealed class GetInvoicesQueryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetInvoicesQuery, PagedResponse<InvoiceResponse>>
{
    public async Task<PagedResponse<InvoiceResponse>> Handle(GetInvoicesQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page ?? 1;
        var pageSize = request.PageSize ?? GetInvoicesQuery.DefaultPageSize;
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        // The company filter comes first and is never optional; the (CompanyId, DueDate) index serves it.
        var query =
            from invoice in db.Invoices.AsNoTracking()
            join counterparty in db.Counterparties.AsNoTracking() on invoice.CounterpartyId equals counterparty.Id
            where invoice.CompanyId == currentUser.CompanyId
            select new { invoice, counterparty.Name, counterparty.Kind };

        if (request.CounterpartyId is { } counterpartyId)
            query = query.Where(x => x.invoice.CounterpartyId == counterpartyId);

        // "open" means unpaid, so it includes the overdue ones; "overdue" is the unpaid subset past its due date.
        query = request.Status?.ToLowerInvariant() switch
        {
            "open" => query.Where(x => x.invoice.PaidDate == null),
            "paid" => query.Where(x => x.invoice.PaidDate != null),
            "overdue" => query.Where(x => x.invoice.PaidDate == null && x.invoice.DueDate < today),
            _ => query,
        };

        // Id breaks ties so pages never overlap.
        query = query.OrderBy(x => x.invoice.DueDate).ThenBy(x => x.invoice.Id);

        var totalCount = await query.CountAsync(cancellationToken);
        var rows = await query.Skip((page - 1) * pageSize).Take(pageSize).ToListAsync(cancellationToken);

        var items = rows.Select(x => InvoiceResponse.From(x.invoice, x.Name, x.Kind, today)).ToList();
        return new PagedResponse<InvoiceResponse>(items, page, pageSize, totalCount);
    }
}
