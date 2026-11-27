using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Domain.Enums;

namespace FinPulse.Application.Features.Categories.CreateCategory;

public sealed record CreateCategoryCommand(string Name, CategoryType Type) : ICommand<CategoryResponse>;
