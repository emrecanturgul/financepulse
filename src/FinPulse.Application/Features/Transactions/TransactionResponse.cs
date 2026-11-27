using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.Transactions;

// Flat shape for tables: the category name and type come along, so the client needs no second request.
public sealed record TransactionResponse(
    Guid Id,
    DateOnly Date,
    Guid CategoryId,
    string CategoryName,
    CategoryType Type,
    decimal Amount,
    CurrencyCode Currency,
    decimal AmountTry,
    decimal? ExchangeRateUsed,
    string? Description);
