using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Categories.RenameCategory;

internal sealed class RenameCategoryCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<RenameCategoryCommand, CategoryResponse>
{
    public async Task<CategoryResponse> Handle(RenameCategoryCommand request, CancellationToken cancellationToken)
    {
        // Filtering by company in the same query: an id from another company looks exactly like a missing one.
        var category = await db.Categories
            .SingleOrDefaultAsync(c => c.Id == request.Id && c.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Kategori bulunamadı.");

        var name = request.Name.Trim();
        if (await db.Categories.AnyAsync(c => c.CompanyId == currentUser.CompanyId && c.Name == name && c.Id != category.Id, cancellationToken))
            throw new ConflictException("Bu adla bir kategori zaten var.");

        category.Rename(name);
        await db.SaveChangesAsync(cancellationToken);

        return CategoryResponse.From(category);
    }
}
