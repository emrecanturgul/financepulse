using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Invoices.PayInvoice;

public sealed record PayInvoiceCommand(Guid Id, DateOnly PaidDate) : ICommand<InvoiceResponse>;
