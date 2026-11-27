using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.Transactions.CreateTransaction;

// No exchange rate in the request: the server picks the official rate for the date, so a client cannot choose a convenient one.
public sealed record CreateTransactionCommand(
    Guid CategoryId,
    DateOnly Date,
    decimal Amount,
    CurrencyCode Currency,
    string? Description) : ICommand<TransactionResponse>;
