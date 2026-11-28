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
    private sealed record Row(Guid Id, string Name, decimal Amount, int Count);

    public async Task<CategoryBreakdownResponse> Handle(GetCategoryBreakdownQuery request, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetTurkeyToday();
        var (rangeFrom, rangeTo) = ReportPeriod.Resolve(request.From, request.To, today);
        var type = request.Type ?? CategoryType.Expense;
        ReportValuationParser.TryParse(request.Valuation, out var valuation);

        var scale = valuation == ReportValuation.Real ? await RealValuation.LoadScaleAsync(db, cancellationToken) : null;

        var rows = scale is null
            ? await NominalRowsAsync(type, rangeFrom, rangeTo, cancellationToken)
            : await RealRowsAsync(type, rangeFrom, rangeTo, scale, cancellationToken);

        var total = rows.Sum(r => r.Amount);
        var items = rows
            .OrderByDescending(r => r.Amount).ThenBy(r => r.Name, StringComparer.Ordinal)
            .Select(r => new CategoryBreakdownItem(
                r.Id, r.Name, r.Amount,
                total == 0 ? 0m : Math.Round(r.Amount / total, 4, MidpointRounding.AwayFromZero),
                r.Count))
            .ToList();

        return new CategoryBreakdownResponse(rangeFrom, rangeTo, type, total, items,
            ReportValuationParser.ToText(valuation),
            scale?.BaseMonthText,
            scale?.MonthsWithoutOwnValue(rangeFrom, rangeTo) ?? []);
    }

    // Categories without transactions in the range never appear: the grouping starts from the transactions.
    private async Task<List<Row>> NominalRowsAsync(CategoryType type, DateOnly rangeFrom, DateOnly rangeTo, CancellationToken cancellationToken) =>
        await (
                from transaction in db.Transactions.AsNoTracking()
                join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
                where transaction.CompanyId == currentUser.CompanyId
                      && category.Type == type
                      && transaction.Date >= rangeFrom && transaction.Date <= rangeTo
                group transaction by new { category.Id, category.Name } into g
                select new Row(g.Key.Id, g.Key.Name, g.Sum(t => t.AmountTry), g.Count()))
            .ToListAsync(cancellationToken);

    // Still one query: the database sums per (category, month); the CPI factor is applied per month in memory.
    private async Task<List<Row>> RealRowsAsync(
        CategoryType type, DateOnly rangeFrom, DateOnly rangeTo, CpiScale scale, CancellationToken cancellationToken)
    {
        var monthly = await (
                from transaction in db.Transactions.AsNoTracking()
                join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
                where transaction.CompanyId == currentUser.CompanyId
                      && category.Type == type
                      && transaction.Date >= rangeFrom && transaction.Date <= rangeTo
                group transaction by new { category.Id, category.Name, transaction.Date.Year, transaction.Date.Month } into g
                select new { g.Key.Id, g.Key.Name, g.Key.Year, g.Key.Month, Amount = g.Sum(t => t.AmountTry), Count = g.Count() })
            .ToListAsync(cancellationToken);

        // Unrounded per-category sums first, one rounding at the end.
        return monthly
            .GroupBy(x => new { x.Id, x.Name })
            .Select(g => new Row(
                g.Key.Id, g.Key.Name,
                CpiScale.Round(g.Sum(x => x.Amount * scale.FactorFor(new DateOnly(x.Year, x.Month, 1)))),
                g.Sum(x => x.Count)))
            .ToList();
    }
}
