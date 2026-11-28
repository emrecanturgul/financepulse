using FluentValidation;

namespace FinPulse.Application.Features.Transactions.GetTransactions;

internal sealed class GetTransactionsQueryValidator : AbstractValidator<GetTransactionsQuery>
{
    public GetTransactionsQueryValidator()
    {
        // The upper bound keeps (page - 1) * pageSize inside int; nobody pages that far by hand.
        RuleFor(x => x.Page).InclusiveBetween(1, 100_000).WithName("Sayfa");
        // The upper bound keeps one request from pulling the whole table.
        RuleFor(x => x.PageSize).InclusiveBetween(1, GetTransactionsQuery.MaxPageSize).WithName("Sayfa boyutu");
        RuleFor(x => x.To).GreaterThanOrEqualTo(x => x.From)
            .When(x => x.From is not null && x.To is not null)
            .WithMessage("Bitiş tarihi başlangıç tarihinden önce olamaz.").WithName("Bitiş tarihi");
        RuleFor(x => x.Type).IsInEnum().WithName("Tür");
        RuleFor(x => x.Currency).IsInEnum().WithName("Para birimi");
        RuleFor(x => x.Search).MaximumLength(100).WithName("Arama");
        RuleFor(x => x.Sort)
            .Must(sort => sort is null || GetTransactionsQuery.SortOptions.Contains(sort))
            .WithMessage("Sıralama date, -date, amount ya da -amount olmalıdır.").WithName("Sıralama");
    }
}
