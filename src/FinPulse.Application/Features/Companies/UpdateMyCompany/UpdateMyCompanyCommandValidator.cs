using FluentValidation;

namespace FinPulse.Application.Features.Companies.UpdateMyCompany;

internal sealed class UpdateMyCompanyCommandValidator : AbstractValidator<UpdateMyCompanyCommand>
{
    public UpdateMyCompanyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200).WithName("Şirket adı");

        // VKN has 10 digits, TCKN (sole proprietors) 11. Empty means "not given".
        RuleFor(x => x.TaxNumber!)
            .Matches(@"^(\d{10}|\d{11})$").WithMessage("'Vergi numarası' 10 (VKN) ya da 11 (TCKN) haneli olmalıdır.")
            .When(x => !string.IsNullOrWhiteSpace(x.TaxNumber));
    }
}
