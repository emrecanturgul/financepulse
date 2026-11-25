using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Users.CreateUser;

internal sealed class CreateUserCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    IPasswordHasher passwordHasher,
    TimeProvider timeProvider) : IRequestHandler<CreateUserCommand, CreatedUserResponse>
{
    public async Task<CreatedUserResponse> Handle(CreateUserCommand request, CancellationToken cancellationToken)
    {
        var email = User.NormalizeEmail(request.Email);

        // Emails are unique across all companies, because login only asks for the email.
        if (await db.Users.AnyAsync(user => user.Email == email, cancellationToken))
            throw new ConflictException("Bu e-posta adresiyle kayıtlı bir kullanıcı var.");

        var user = new User(
            currentUser.CompanyId,
            email,
            passwordHasher.Hash(request.Password),
            request.FullName,
            request.Role,
            timeProvider.GetUtcNow());

        db.Users.Add(user);
        await db.SaveChangesAsync(cancellationToken);

        return new CreatedUserResponse(user.Id);
    }
}
