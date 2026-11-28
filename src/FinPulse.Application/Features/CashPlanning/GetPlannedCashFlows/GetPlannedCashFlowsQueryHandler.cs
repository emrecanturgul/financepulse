using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.CashPlanning.GetPlannedCashFlows;

internal sealed class GetPlannedCashFlowsQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetPlannedCashFlowsQuery, IReadOnlyList<PlannedCashFlowResponse>>
{
    public async Task<IReadOnlyList<PlannedCashFlowResponse>> Handle(GetPlannedCashFlowsQuery request, CancellationToken cancellationToken)
    {
        var rows = await (
            from plan in db.PlannedCashFlows.AsNoTracking()
            join category in db.Categories.AsNoTracking() on plan.CategoryId equals category.Id
            where plan.CompanyId == currentUser.CompanyId
            orderby plan.StartDate, plan.Description
            select new { plan, category })
            .ToListAsync(cancellationToken);

        return rows.Select(row => PlannedCashFlowResponse.From(row.plan, row.category)).ToList();
    }
}
