using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Counterparties.CreateCounterparty;

internal sealed class CreateCounterpartyCommandHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CreateCounterpartyCommand, CounterpartyResponse>
{
    public async Task<CounterpartyResponse> Handle(CreateCounterpartyCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();

        // Friendly 409 for the normal case; the unique index (CompanyId, Name) still catches a simultaneous duplicate.
        if (await db.Counterparties.AnyAsync(c => c.CompanyId == currentUser.CompanyId && c.Name == name, cancellationToken))
            throw new ConflictException("Bu adla bir cari zaten var.");

        var counterparty = new Counterparty(currentUser.CompanyId, name, request.Kind, request.TaxNumber, timeProvider.GetUtcNow());
        db.Counterparties.Add(counterparty);
        await db.SaveChangesAsync(cancellationToken);

        return new CounterpartyResponse(counterparty.Id, counterparty.Name, counterparty.Kind, counterparty.TaxNumber, 0, null);
    }
}
