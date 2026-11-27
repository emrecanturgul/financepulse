using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Categories.GetCategories;

internal sealed class GetCategoriesQueryHandler(IAppDbContext db, ICurrentUser currentUser)
    : IRequestHandler<GetCategoriesQuery, IReadOnlyList<CategoryResponse>>
{
    public async Task<IReadOnlyList<CategoryResponse>> Handle(GetCategoriesQuery request, CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking()
            .Where(category => category.CompanyId == currentUser.CompanyId)
            // Income first, then expenses, each alphabetical. Not OrderBy(Type): enums are stored as text, and "Expense" < "Income".
            .OrderBy(category => category.Type == CategoryType.Income ? 0 : 1).ThenBy(category => category.Name)
            .Select(category => new CategoryResponse(category.Id, category.Name, category.Type))
            .ToListAsync(cancellationToken);
}
