using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Categories.CreateCategory;

internal sealed class CreateCategoryCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<CreateCategoryCommand, CategoryResponse>
{
    public async Task<CategoryResponse> Handle(CreateCategoryCommand request, CancellationToken cancellationToken)
    {
        var name = request.Name.Trim();

        // Friendly 409 for the normal case; the unique index (CompanyId, Name) still catches a simultaneous duplicate.
        if (await db.Categories.AnyAsync(c => c.CompanyId == currentUser.CompanyId && c.Name == name, cancellationToken))
            throw new ConflictException("Bu adla bir kategori zaten var.");

        var category = new Category(currentUser.CompanyId, name, request.Type);
        db.Categories.Add(category);
        await db.SaveChangesAsync(cancellationToken);

        return CategoryResponse.From(category);
    }
}
