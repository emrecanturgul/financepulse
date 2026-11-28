using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Common;
using FinPulse.Application.Exceptions;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.CashPlanning.GetUpcomingCashFlows;

internal sealed class GetUpcomingCashFlowsQueryHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<GetUpcomingCashFlowsQuery, IReadOnlyList<UpcomingCashFlowResponse>>
{
    public async Task<IReadOnlyList<UpcomingCashFlowResponse>> Handle(GetUpcomingCashFlowsQuery request, CancellationToken cancellationToken)
    {
        var today = timeProvider.GetTurkeyToday();
        // Not named "from"/"to": "from" is a keyword inside LINQ query syntax.
        var windowStart = request.From ?? today;
        var windowEnd = request.To ?? windowStart.AddDays(GetUpcomingCashFlowsQuery.DefaultDays);

        // The validator only sees what the client sent; a lone "from" far in the past is caught here after the defaults.
        if (windowEnd.DayNumber - windowStart.DayNumber > GetUpcomingCashFlowsQuery.MaxDays || windowEnd < windowStart)
            throw new ValidationException([new ValidationFailure("To", "Tarih aralığı 0 ile 366 gün arasında olmalıdır.")]);

        // Only items whose life overlaps the window are loaded; the dates themselves are expanded in memory.
        var rows = await (
            from plan in db.PlannedCashFlows.AsNoTracking()
            join category in db.Categories.AsNoTracking() on plan.CategoryId equals category.Id
            where plan.CompanyId == currentUser.CompanyId
                && plan.StartDate <= windowEnd
                && (plan.EndDate == null || plan.EndDate >= windowStart)
            select new { plan, category })
            .ToListAsync(cancellationToken);

        return rows
            .SelectMany(row => row.plan.OccurrencesBetween(windowStart, windowEnd).Select(date => new UpcomingCashFlowResponse(
                row.plan.Id, date, row.plan.Description, row.category.Name, row.category.Type,
                row.plan.Amount.Amount, row.plan.Amount.Currency)))
            .OrderBy(item => item.Date).ThenBy(item => item.Description)
            .ToList();
    }
}
