using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Auth.Register;

internal sealed class RegisterCommandHandler(
    IAppDbContext db,
    IPasswordHasher passwordHasher,
    SessionIssuer sessionIssuer,
    TimeProvider timeProvider) : IRequestHandler<RegisterCommand, AuthResult>
{
    public async Task<AuthResult> Handle(RegisterCommand request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);

        // Friendly 409 for the common case; the unique index still guards against two simultaneous sign-ups.
        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
            throw new ConflictException("Bu e-posta adresiyle kayıtlı bir kullanıcı var.");

        var now = timeProvider.GetUtcNow();
        var company = new Company(request.CompanyName, taxNumber: null, now);
        var user = new User(company.Id, email, passwordHasher.Hash(request.Password), request.FullName, UserRole.Manager, now);

        db.Companies.Add(company);
        db.Users.Add(user);
        var session = sessionIssuer.Issue(user);

        // One SaveChanges is one transaction: company, manager and first session are stored together or not at all.
        await db.SaveChangesAsync(cancellationToken);

        return session;
    }
}
