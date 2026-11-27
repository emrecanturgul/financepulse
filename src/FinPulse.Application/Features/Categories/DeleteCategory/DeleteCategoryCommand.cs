using FinPulse.Application.Abstractions.Messaging;

namespace FinPulse.Application.Features.Categories.DeleteCategory;

public sealed record DeleteCategoryCommand(Guid Id) : ICommand<bool>;
