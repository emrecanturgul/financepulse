using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Transactions.GetTransaction;

public sealed record GetTransactionQuery(Guid Id) : IQuery<TransactionResponse>;
