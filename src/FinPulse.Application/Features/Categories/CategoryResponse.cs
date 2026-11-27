using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Categories;

public sealed record CategoryResponse(Guid Id, string Name, CategoryType Type)
{
    public static CategoryResponse From(Category category) => new(category.Id, category.Name, category.Type);
}
