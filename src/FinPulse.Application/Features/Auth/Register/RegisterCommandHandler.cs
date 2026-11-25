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
    ITokenProvider tokenProvider,
    TimeProvider timeProvider) : IRequestHandler<RegisterCommand, AuthResponse>
{
    public async Task<AuthResponse> Handle(RegisterCommand request, CancellationToken cancellationToken)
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

        // One SaveChanges is one transaction: a company is never left without its manager.
        await db.SaveChangesAsync(cancellationToken);

        var token = tokenProvider.CreateAccessToken(user);
        return new AuthResponse(token.Token, token.ExpiresAt);
    }
}
