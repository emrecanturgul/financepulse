using FluentValidation;

namespace FinPulse.Application.Features.Invoices.GetInvoices;

internal sealed class GetInvoicesQueryValidator : AbstractValidator<GetInvoicesQuery>
{
    public GetInvoicesQueryValidator()
    {
        // The upper bound keeps (page - 1) * pageSize inside int; nobody pages that far by hand.
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000).WithName("Sayfa");
        // The upper bound keeps one request from pulling the whole table.
        RuleFor(x => x.PageSize).InclusiveBetween(1, GetInvoicesQuery.MaxPageSize).WithName("Sayfa boyutu");
        RuleFor(x => x.Status)
            .Must(status => status is null || GetInvoicesQuery.StatusOptions.Contains(status, StringComparer.OrdinalIgnoreCase))
            .WithMessage("Durum open, paid ya da overdue olmalıdır.").WithName("Durum");
    }
}
