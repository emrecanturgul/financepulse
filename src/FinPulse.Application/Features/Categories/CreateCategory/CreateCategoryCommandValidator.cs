using FluentValidation;

namespace FinPulse.Application.Features.Categories.CreateCategory;

internal sealed class CreateCategoryCommandValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryCommandValidator()
    {
        // Same limit as the column, so a valid request can always be saved.
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Kategori adı");
        RuleFor(x => x.Type).IsInEnum().WithName("Kategori türü");
    }
}
