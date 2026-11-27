using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Transactions.GetTransactions;

internal sealed class GetTransactionsQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetTransactionsQuery, PagedResponse<TransactionResponse>>
{
    public async Task<PagedResponse<TransactionResponse>> Handle(GetTransactionsQuery request, CancellationToken cancellationToken)
    {
        var page = request.Page ?? 1;
        var pageSize = request.PageSize ?? GetTransactionsQuery.DefaultPageSize;

        // The company filter comes first and is never optional; the (CompanyId, Date) index serves it.
        var query =
            from transaction in db.Transactions.AsNoTracking()
            join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
            where transaction.CompanyId == currentUser.CompanyId
            select new { transaction, category };

        if (request.From is { } from) query = query.Where(x => x.transaction.Date >= from);
        if (request.To is { } to) query = query.Where(x => x.transaction.Date <= to);
        if (request.CategoryId is { } categoryId) query = query.Where(x => x.transaction.CategoryId == categoryId);
        if (request.Type is { } type) query = query.Where(x => x.category.Type == type);
        if (request.Currency is { } currency) query = query.Where(x => x.transaction.Amount.Currency == currency);
        if (!string.IsNullOrWhiteSpace(request.Search))
        {
            // Lowered on both sides for a case-insensitive match; EF sends the term as a parameter, so it cannot inject SQL.
            var term = request.Search.Trim().ToLowerInvariant();
            query = query.Where(x => x.transaction.Description != null && x.transaction.Description.ToLower().Contains(term));
        }

        // Amount sorts by the TRY value, the only figure comparable across currencies. Id breaks ties so pages never overlap.
        query = request.Sort switch
        {
            "date" => query.OrderBy(x => x.transaction.Date).ThenBy(x => x.transaction.Id),
            "amount" => query.OrderBy(x => x.transaction.AmountTry).ThenBy(x => x.transaction.Id),
            "-amount" => query.OrderByDescending(x => x.transaction.AmountTry).ThenBy(x => x.transaction.Id),
            _ => query.OrderByDescending(x => x.transaction.Date).ThenByDescending(x => x.transaction.Id),
        };

        var totalCount = await query.CountAsync(cancellationToken);
        var items = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(x => new TransactionResponse(
                x.transaction.Id, x.transaction.Date, x.category.Id, x.category.Name, x.category.Type,
                x.transaction.Amount.Amount, x.transaction.Amount.Currency, x.transaction.AmountTry,
                x.transaction.ExchangeRateUsed, x.transaction.Description))
            .ToListAsync(cancellationToken);

        return new PagedResponse<TransactionResponse>(items, page, pageSize, totalCount);
    }
}
