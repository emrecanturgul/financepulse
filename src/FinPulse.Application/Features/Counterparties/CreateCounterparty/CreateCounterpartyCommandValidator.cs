using FluentValidation;

namespace FinPulse.Application.Features.Counterparties.CreateCounterparty;

internal sealed class CreateCounterpartyCommandValidator : AbstractValidator<CreateCounterpartyCommand>
{
    public CreateCounterpartyCommandValidator()
    {
        // Same limit as the column, so a valid request can always be saved.
        RuleFor(x => x.Name).NotEmpty().MaximumLength(200).WithName("Ad");
        RuleFor(x => x.Kind).IsInEnum().WithName("Tür");
        // [0-9], not \d: \d would also accept non-ASCII digits.
        RuleFor(x => x.TaxNumber)
            .Matches("^[0-9]{10,11}$").When(x => !string.IsNullOrWhiteSpace(x.TaxNumber))
            .WithMessage("Vergi numarası 10 (VKN) ya da 11 (TCKN) haneli rakamlardan oluşmalıdır.")
            .WithName("Vergi numarası");
    }
}
