using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Budgets.GetBudgets;

internal sealed class GetBudgetsQueryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetBudgetsQuery, IReadOnlyList<BudgetResponse>>
{
    public async Task<IReadOnlyList<BudgetResponse>> Handle(GetBudgetsQuery request, CancellationToken cancellationToken)
    {
        var month = MonthText.ResolveOrCurrent(request.Month, timeProvider);

        var rows = await (
            from budget in db.Budgets.AsNoTracking()
            join category in db.Categories.AsNoTracking() on budget.CategoryId equals category.Id
            where budget.CompanyId == currentUser.CompanyId && budget.Month == month
            orderby category.Name
            select new { budget, category.Name }).ToListAsync(cancellationToken);

        return rows.Select(x => BudgetResponse.From(x.budget, x.Name)).ToList();
    }
}
