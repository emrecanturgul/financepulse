using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.CashPlanning.GetCashPosition;

internal sealed class GetCashPositionQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCashPositionQuery, CashPositionResponse>
{
    public async Task<CashPositionResponse> Handle(GetCashPositionQuery request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == currentUser.CompanyId, cancellationToken)
            ?? throw new UnauthorizedException("Oturum geçersiz. Lütfen yeniden giriş yapın.");

        return CashPositionResponse.From(company);
    }
}
