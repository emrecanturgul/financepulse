using FluentValidation;

namespace FinPulse.Application.Features.Invoices.GetInvoices;

internal sealed class GetInvoicesQueryValidator : AbstractValidator<GetInvoicesQuery>
{
    public GetInvoicesQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithName("Sayfa");
        // The upper bound keeps one request from pulling the whole table.
        RuleFor(x => x.PageSize).InclusiveBetween(1, GetInvoicesQuery.MaxPageSize).WithName("Sayfa boyutu");
        RuleFor(x => x.Status)
            .Must(status => status is null || GetInvoicesQuery.StatusOptions.Contains(status, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Durum open, paid ya da overdue olmalıdır.").WithName("Durum");
    }
}
