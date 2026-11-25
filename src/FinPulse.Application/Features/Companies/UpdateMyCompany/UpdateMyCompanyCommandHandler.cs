using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Companies.UpdateMyCompany;

internal sealed class UpdateMyCompanyCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<UpdateMyCompanyCommand, CompanyResponse>
{
    public async Task<CompanyResponse> Handle(UpdateMyCompanyCommand request, CancellationToken cancellationToken)
    {
        var company = await db.Companies.SingleOrDefaultAsync(c => c.Id == currentUser.CompanyId, cancellationToken)
            ?? throw new UnauthorizedException("Oturum geçersiz. Lütfen yeniden giriş yapın.");

        company.UpdateDetails(request.Name, request.TaxNumber);
        await db.SaveChangesAsync(cancellationToken);

        return CompanyResponse.From(company);
    }
}
