using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.CashPlanning.UpdateCashPosition;

internal sealed class UpdateCashPositionCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<UpdateCashPositionCommand, CashPositionResponse>
{
    public async Task<CashPositionResponse> Handle(UpdateCashPositionCommand request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.SingleOrDefaultAsync(c => c.Id == currentUser.CompanyId, cancellationToken)
            ?? throw new UnauthorizedException("Oturum geçersiz. Lütfen yeniden giriş yapın.");

        company.SetCashPosition(request.OpeningBalance, request.OpeningBalanceDate, request.MinimumCashBuffer);
        await db.SaveChangesAsync(cancellationToken);

        return CashPositionResponse.From(company);
    }
}
