using FluentValidation;

namespace FinPulse.Application.Features.Counterparties.GetCounterparties;

internal sealed class GetCounterpartiesQueryValidator : AbstractValidator<GetCounterpartiesQuery>
{
    public GetCounterpartiesQueryValidator() =>
        RuleFor(x => x.Kind).IsInEnum().WithName("Tür");
}
