using FluentValidation;

namespace FinPulse.Application.Features.Budgets.GetBudgetUsage;

internal sealed class GetBudgetUsageQueryValidator : AbstractValidator<GetBudgetUsageQuery>
{
    public GetBudgetUsageQueryValidator() =>
        RuleFor(x => x.Month).MustBeMonth().When(x => x.Month is not null).WithName("Ay");
}
