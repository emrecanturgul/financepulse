using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.Invoices;

// Amount stays in the invoice's own currency; no TRY conversion here.
public sealed record InvoiceResponse(
    Guid Id,
    Guid CounterpartyId,
    string CounterpartyName,
    CounterpartyKind Kind,
    string Number,
    decimal Amount,
    CurrencyCode Currency,
    DateOnly IssueDate,
    DateOnly DueDate,
    DateOnly? PaidDate,
    int? DelayDays,
    bool IsOverdue)
{
    // today is passed in (from TimeProvider) so "overdue" is decided in one place and can be tested.
    public static InvoiceResponse From(Invoice invoice, string counterpartyName, CounterpartyKind kind, DateOnly today) =>
        new(invoice.Id, invoice.CounterpartyId, counterpartyName, kind, invoice.Number,
            invoice.Amount.Amount, invoice.Amount.Currency, invoice.IssueDate, invoice.DueDate, invoice.PaidDate,
            invoice.DelayDays, invoice.PaidDate is null && invoice.DueDate < today);
}
