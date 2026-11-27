using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Categories.RenameCategory;

// The id comes from the route; the type is not editable (see Category.Rename).
public sealed record RenameCategoryCommand(Guid Id, string Name) : ICommand<CategoryResponse>;
