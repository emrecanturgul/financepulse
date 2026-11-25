using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Auth.GetCurrentUser;

internal sealed class GetCurrentUserQueryHandler(IAppDbContext db)
    : IRequestHandler<GetCurrentUserQuery, CurrentUserResponse>
{
    public async Task<CurrentUserResponse> Handle(GetCurrentUserQuery request, CancellationToken cancellationToken)
    {
        // Projection reads only the needed columns and tracks nothing, which suits a read-only query.
        var currentUser = await db.Users
            .Where(user => user.Id == request.UserId)
            .Join(db.Companies, user => user.CompanyId, company => company.Id,
                (user, company) => new CurrentUserResponse(
                    user.Id, user.Email, user.FullName, user.Role, company.Id, company.Name))
            .SingleOrDefaultAsync(cancellationToken);

        // A valid token for a user that no longer exists is a dead session, not a missing resource.
        return currentUser ?? throw new UnauthorizedException("Oturum geçersiz. Lütfen yeniden giriş yapın.");
    }
}
