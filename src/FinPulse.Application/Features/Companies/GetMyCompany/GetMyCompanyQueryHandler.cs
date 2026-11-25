using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Companies.GetMyCompany;

internal sealed class GetMyCompanyQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetMyCompanyQuery, CompanyResponse>
{
    public async Task<CompanyResponse> Handle(GetMyCompanyQuery request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.AsNoTracking()
            .SingleOrDefaultAsync(c => c.Id == currentUser.CompanyId, cancellationToken);

        // Companies cannot be deleted, so a missing row means the token outlived its data: treat it as a dead session.
        return company is null
            ? throw new UnauthorizedException("Oturum geçersiz. Lütfen yeniden giriş yapın.")
            : CompanyResponse.From(company);
    }
}
