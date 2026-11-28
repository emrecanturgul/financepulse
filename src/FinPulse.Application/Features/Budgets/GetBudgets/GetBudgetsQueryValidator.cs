using FluentValidation;

namespace FinPulse.Application.Features.Budgets.GetBudgets;

internal sealed class GetBudgetsQueryValidator : AbstractValidator<GetBudgetsQuery>
{
    public GetBudgetsQueryValidator() =>
        RuleFor(x => x.Month).MustBeMonth().When(x => x.Month is not null).WithName("Ay");
}
