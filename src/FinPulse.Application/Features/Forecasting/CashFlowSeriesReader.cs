using FinPulse.Application.Abstractions;
using FinPulse.Application.Common;
using FinPulse.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Forecasting;

// Takes the company id instead of ICurrentUser: the retraining job has no signed-in user.
// A request handler must pass the id from the token, never one sent by the client.
public sealed class CashFlowSeriesReader(IAppDbContext db, TimeProvider timeProvider)
{
    // From the first transaction to yesterday; null when there is nothing to learn from yet.
    public async Task<CashFlowSeries?> ReadAsync(Guid companyId, CancellationToken cancellationToken)
    {
        // Today is still being entered, so its total would look lower than it really is.
        var lastDay = timeProvider.GetTurkeyToday().AddDays(-1);

        // The database nets each day; AmountTry already holds the rate of the transaction date.
        var flows = await (
                from transaction in db.Transactions.AsNoTracking()
                join category in db.Categories.AsNoTracking() on transaction.CategoryId equals category.Id
                where transaction.CompanyId == companyId && transaction.Date <= lastDay
                group new { transaction.AmountTry, category.Type } by transaction.Date into day
                select new DailyCashFlow(
                    day.Key,
                    day.Sum(t => t.Type == CategoryType.Income ? t.AmountTry : -t.AmountTry)))
            .ToListAsync(cancellationToken);

        return flows.Count == 0
            ? null
            : CashFlowSeries.Build(flows, flows.Min(flow => flow.Date), lastDay);
    }
}
