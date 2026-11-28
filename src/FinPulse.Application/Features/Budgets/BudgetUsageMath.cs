using FinPulse.Domain.Entities;

namespace FinPulse.Application.Features.Budgets;

// The one definition of "spent" and "usage", shared by GET /api/budgets/usage and the threshold notification,
// so the number in a toast can never disagree with the number on the budget screen.
public static class BudgetUsageMath
{
    // Budgets are in TRY and the budget screen counts every transaction of the category in the month.
    public static IQueryable<Transaction> InMonth(this IQueryable<Transaction> transactions, Guid companyId, DateOnly month)
    {
        var next = month.AddMonths(1);
        return transactions.Where(t => t.CompanyId == companyId && t.Date >= month && t.Date < next);
    }

    // Amount > 0 is a domain invariant of Budget, so the division is safe.
    public static decimal Usage(decimal spent, decimal budget) =>
        Math.Round(spent / budget, 4, MidpointRounding.AwayFromZero);

    // The highest threshold (100, then 80) that this spending step crossed, or null.
    // Crossing means before < limit <= after, compared on exact amounts so rounding cannot fire a threshold early.
    // Crossing 100 from below 80 in one step returns only 100.
    public static int? CrossedThreshold(decimal budget, decimal spentBefore, decimal spentAfter)
    {
        foreach (var percent in (int[])[100, 80])
        {
            var limit = budget * percent / 100m;
            if (spentBefore < limit && limit <= spentAfter)
                return percent;
        }

        return null;
    }
}
