using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;

namespace FinPulse.Application.Features.Invoices.GetInvoices;

// Parameter names are the query string names (?counterpartyId=&status=&page=&pageSize=).
// Status is text (open|paid|overdue, any case) because the default enum binder is case-sensitive.
public sealed record GetInvoicesQuery(Guid? CounterpartyId, string? Status, int? Page, int? PageSize)
    : IQuery<PagedResponse<InvoiceResponse>>
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
    public static readonly string[] StatusOptions = ["open", "paid", "overdue"];
}
