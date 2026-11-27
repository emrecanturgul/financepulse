using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Categories.DeleteCategory;

internal sealed class DeleteCategoryCommandHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<DeleteCategoryCommand, bool>
{
    public async Task<bool> Handle(DeleteCategoryCommand request, CancellationToken cancellationToken)
    {
        var category = await db.Categories
            .SingleOrDefaultAsync(c => c.Id == request.Id && c.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Kategori bulunamadı.");

        // History must not disappear with its category; the foreign key (Restrict) would also refuse, but as a 500.
        if (await db.Transactions.AnyAsync(t => t.CategoryId == category.Id, cancellationToken))
            throw new ConflictException("Bu kategoride işlem olduğu için silinemez.");

        db.Categories.Remove(category);
        await db.SaveChangesAsync(cancellationToken);
        return true;
    }
}
