using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.Invoices.CreateInvoice;

public sealed record CreateInvoiceCommand(
    Guid CounterpartyId,
    string Number,
    decimal Amount,
    CurrencyCode Currency,
    DateOnly IssueDate,
    DateOnly DueDate) : ICommand<InvoiceResponse>;
