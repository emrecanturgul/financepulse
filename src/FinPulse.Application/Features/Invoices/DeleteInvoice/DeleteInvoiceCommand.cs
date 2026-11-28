using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Invoices.DeleteInvoice;

public sealed record DeleteInvoiceCommand(Guid Id) : ICommand<bool>;
