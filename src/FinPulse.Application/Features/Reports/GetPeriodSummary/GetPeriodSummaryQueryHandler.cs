using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Reports.GetPeriodSummary;

internal sealed class GetPeriodSummaryQueryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetPeriodSummaryQuery, PeriodSummaryResponse>
{
    public async Task<PeriodSummaryResponse> Handle(GetPeriodSummaryQuery request, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetTurkeyToday();
        var (rangeFrom, rangeTo) = ReportPeriod.Resolve(request.From, request.To, today);
        PeriodGroupingParser.TryParse(request.GroupBy, out var groupBy);

        // The database sums per (day, type): at most ~3.7k rows for the 5-year limit; buckets are filled in memory.
        var sums = await (
                from transaction in db.Transactions.AsNoTracking()
                join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
                where transaction.CompanyId == currentUser.CompanyId
                      && transaction.Date >= rangeFrom && transaction.Date <= rangeTo
                group transaction by new { transaction.Date, category.Type } into g
                select new { g.Key.Date, g.Key.Type, Total = g.Sum(t => t.AmountTry) })
            .ToListAsync(cancellationToken);

        var days = sums
            .GroupBy(x => x.Date)
            .Select(g => new DailyTotal(
                g.Key,
                g.Where(x => x.Type == CategoryType.Income).Sum(x => x.Total),
                g.Where(x => x.Type == CategoryType.Expense).Sum(x => x.Total)));

        var buckets = PeriodBuckets.Build(rangeFrom, rangeTo, groupBy, days);
        var income = buckets.Sum(b => b.Income);
        var expense = buckets.Sum(b => b.Expense);

        return new PeriodSummaryResponse(rangeFrom, rangeTo, groupBy.ToString().ToLowerInvariant(),
            new PeriodTotals(income, expense, income - expense), buckets);
    }
}
