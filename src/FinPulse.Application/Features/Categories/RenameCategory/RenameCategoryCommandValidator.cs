using FluentValidation;

namespace FinPulse.Application.Features.Categories.RenameCategory;

internal sealed class RenameCategoryCommandValidator : AbstractValidator<RenameCategoryCommand>
{
    public RenameCategoryCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(100).WithName("Kategori adı");
    }
}
