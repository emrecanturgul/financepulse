using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Transactions.DeleteTransaction;

// Transactions are historical records: correcting one is delete + create, not an in-place edit.
public sealed record DeleteTransactionCommand(Guid Id) : ICommand<bool>;
