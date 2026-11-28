using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Counterparties.GetCounterparties;

internal sealed class GetCounterpartiesQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCounterpartiesQuery, IReadOnlyList<CounterpartyResponse>>
{
    public async Task<IReadOnlyList<CounterpartyResponse>> Handle(GetCounterpartiesQuery request, CancellationToken cancellationToken)
    {
        var counterparties = db.Counterparties.AsNoTracking().Where(c => c.CompanyId == currentUser.CompanyId);
        if (request.Kind is { } kind)
            counterparties = counterparties.Where(c => c.Kind == kind);

        // Open count and average delay are computed by the database, not by loading invoices.
        var rows = await counterparties
            .OrderBy(c => c.Name)
            .Select(c => new
            {
                c.Id,
                c.Name,
                c.Kind,
                c.TaxNumber,
                Open = db.Invoices.Count(i => i.CounterpartyId == c.Id && i.PaidDate == null),
                AverageDelay = db.Invoices
                    .Where(i => i.CounterpartyId == c.Id && i.PaidDate != null)
                    .Average(i => (double?)(i.PaidDate!.Value.DayNumber - i.DueDate.DayNumber)),
            })
            .ToListAsync(cancellationToken);

        return rows
            .Select(r => new CounterpartyResponse(
                r.Id, r.Name, r.Kind, r.TaxNumber, r.Open,
                r.AverageDelay is { } avg ? Math.Round((decimal)avg, 1, MidpointRounding.AwayFromZero) : null))
            .ToList();
    }
}
