using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Counterparties;

// AverageDelayDays is over paid invoices only (negative = pays early), null until one is paid.
public sealed record CounterpartyResponse(
    Guid Id, string Name, CounterpartyKind Kind, string? TaxNumber, int OpenInvoiceCount, decimal? AverageDelayDays);
