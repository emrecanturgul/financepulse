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
        ReportValuationParser.TryParse(request.Valuation, out var valuation);

        // Fails with 409 before the heavy query when real values were asked for but no CPI is stored.
        var scale = valuation == ReportValuation.Real ? await RealValuation.LoadScaleAsync(db, cancellationToken) : null;

        // The database sums per (day, type): at most ~3.7k rows for the 5-year limit; buckets are filled in memory.
        var sums = await (
                from transaction in db.Transactions.AsNoTracking()
                join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
                where transaction.CompanyId == currentUser.CompanyId
                      && transaction.Date >= rangeFrom && transaction.Date <= rangeTo
                group transaction by new { transaction.Date, category.Type } into g
                select new { g.Key.Date, g.Key.Type, Total = g.Sum(t => t.AmountTry) })
            .ToListAsync(cancellationToken);

        // Real mode scales each day by the factor of its month (unrounded); rounding happens once, on the finished buckets.
        var days = sums
            .GroupBy(x => x.Date)
            .Select(g =>
            {
                var factor = scale?.FactorFor(g.Key) ?? 1m;
                return new DailyTotal(
                    g.Key,
                    g.Where(x => x.Type == CategoryType.Income).Sum(x => x.Total) * factor,
                    g.Where(x => x.Type == CategoryType.Expense).Sum(x => x.Total) * factor);
            });

        var buckets = PeriodBuckets.Build(rangeFrom, rangeTo, groupBy, days);
        if (scale is not null)
        {
            // Net is recomputed from the rounded parts so every row of the response adds up exactly.
            buckets = buckets
                .Select(b =>
                {
                    var income = CpiScale.Round(b.Income);
                    var expense = CpiScale.Round(b.Expense);
                    return new PeriodBucket(b.Start, b.End, income, expense, income - expense);
                })
                .ToList();
        }

        var totalIncome = buckets.Sum(b => b.Income);
        var totalExpense = buckets.Sum(b => b.Expense);

        return new PeriodSummaryResponse(rangeFrom, rangeTo, groupBy.ToString().ToLowerInvariant(),
            new PeriodTotals(totalIncome, totalExpense, totalIncome - totalExpense), buckets,
            ReportValuationParser.ToText(valuation),
            scale?.BaseMonthText,
            scale?.MonthsWithoutOwnValue(rangeFrom, rangeTo) ?? []);
    }
}
