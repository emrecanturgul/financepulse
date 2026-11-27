using FluentValidation;

namespace FinPulse.Application.Features.Companies.UpdateMyCompany;

internal sealed class UpdateMyCompanyCommandValidator : AbstractValidator<UpdateMyCompanyCommand>
{
    public UpdateMyCompanyCommandValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200).WithName("Şirket adı");

        // VKN has 10 digits, TCKN (sole proprietors) 11. Empty means "not given".
        RuleFor(x => x.TaxNumber!)
            // [0-9], not \d: in .NET \d also matches Arabic-Indic and full-width digits (security finding S-7).
            .Matches(@"^([0-9]{10}|[0-9]{11})$").WithMessage("'Vergi numarası' 10 (VKN) ya da 11 (TCKN) haneli olmalıdır.")
            .When(x => !string.IsNullOrWhiteSpace(x.TaxNumber));
    }
}
