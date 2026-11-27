using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Categories.GetCategories;

// The whole list: a company has tens of categories, not thousands, so no paging.
public sealed record GetCategoriesQuery : IQuery<IReadOnlyList<CategoryResponse>>;
