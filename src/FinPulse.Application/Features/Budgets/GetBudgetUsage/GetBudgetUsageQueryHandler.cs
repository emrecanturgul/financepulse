using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Budgets.GetBudgetUsage;

internal sealed class GetBudgetUsageQueryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetBudgetUsageQuery, BudgetUsageResponse>
{
    public async Task<BudgetUsageResponse> Handle(GetBudgetUsageQuery request, CancellationToken cancellationToken)
    {
        var month = MonthText.ResolveOrCurrent(request.Month, timeProvider);
        var next = month.AddMonths(1);

        var budgets = await (
            from budget in db.Budgets.AsNoTracking()
            join category in db.Categories.AsNoTracking() on budget.CategoryId equals category.Id
            where budget.CompanyId == currentUser.CompanyId && budget.Month == month
            select new { BudgetId = budget.Id, CategoryId = category.Id, category.Name, budget.Amount })
            .ToListAsync(cancellationToken);

        // One GROUP BY in the database; the transactions of the month are never loaded row by row.
        var spentByCategory = await db.Transactions.AsNoTracking()
            .Where(t => t.CompanyId == currentUser.CompanyId && t.Date >= month && t.Date < next)
            .GroupBy(t => t.CategoryId)
            .Select(g => new { CategoryId = g.Key, Spent = g.Sum(t => t.AmountTry) })
            .ToDictionaryAsync(x => x.CategoryId, x => x.Spent, cancellationToken);

        var items = budgets
            .Select(b =>
            {
                var spent = spentByCategory.GetValueOrDefault(b.CategoryId);
                // Amount > 0 is a domain invariant, so the division is safe.
                return new BudgetUsageItem(b.BudgetId, b.CategoryId, b.Name, b.Amount, spent, b.Amount - spent,
                    Math.Round(spent / b.Amount, 4, MidpointRounding.AwayFromZero));
            })
            .OrderByDescending(i => i.Usage).ThenBy(i => i.CategoryName)
            .ToList();

        return new BudgetUsageResponse(MonthText.Format(month), items.Sum(i => i.Budget), items.Sum(i => i.Spent), items);
    }
}
