using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Reports.GetCategoryBreakdown;

internal sealed class GetCategoryBreakdownQueryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetCategoryBreakdownQuery, CategoryBreakdownResponse>
{
    public async Task<CategoryBreakdownResponse> Handle(GetCategoryBreakdownQuery request, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetTurkeyToday();
        var (rangeFrom, rangeTo) = ReportPeriod.Resolve(request.From, request.To, today);
        var type = request.Type ?? CategoryType.Expense;

        // Categories without transactions in the range never appear: the grouping starts from the transactions.
        var rows = await (
                from transaction in db.Transactions.AsNoTracking()
                join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
                where transaction.CompanyId == currentUser.CompanyId
                      && category.Type == type
                      && transaction.Date >= rangeFrom && transaction.Date <= rangeTo
                group transaction by new { category.Id, category.Name } into g
                select new { g.Key.Id, g.Key.Name, Amount = g.Sum(t => t.AmountTry), Count = g.Count() })
            .ToListAsync(cancellationToken);

        var total = rows.Sum(r => r.Amount);
        var items = rows
            .OrderByDescending(r => r.Amount).ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => new CategoryBreakdownItem(
                r.Id, r.Name, r.Amount,
                total == 0 ? 0m : Math.Round(r.Amount / total, 4, MidpointRounding.AwayFromZero),
                r.Count))
            .ToList();

        return new CategoryBreakdownResponse(rangeFrom, rangeTo, type, total, items);
    }
}
