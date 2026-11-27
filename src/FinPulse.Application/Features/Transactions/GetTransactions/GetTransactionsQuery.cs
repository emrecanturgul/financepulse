using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.Transactions.GetTransactions;

// Every filter is optional; the parameter names are the query string names (?from=&to=&categoryId=...).
public sealed record GetTransactionsQuery(
    DateOnly? From,
    DateOnly? To,
    Guid? CategoryId,
    CategoryType? Type,
    CurrencyCode? Currency,
    string? Search,
    string? Sort,
    int? Page,
    int? PageSize) : IQuery<PagedResponse<TransactionResponse>>
{
    public const int DefaultPageSize = 50;
    public const int MaxPageSize = 200;
    public static readonly string[] SortOptions = ["date", "-date", "amount", "-amount"];
}
