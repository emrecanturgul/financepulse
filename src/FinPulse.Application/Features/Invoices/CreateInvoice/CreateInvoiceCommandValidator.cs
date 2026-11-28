using FluentValidation;

namespace FinPulse.Application.Features.Invoices.CreateInvoice;

internal sealed class CreateInvoiceCommandValidator : AbstractValidator<CreateInvoiceCommand>
{
    public CreateInvoiceCommandValidator()
    {
        RuleFor(x => x.CounterpartyId).NotEmpty().WithName("Cari");
        // Same limit as the column, so a valid request can always be saved.
        RuleFor(x => x.Number).NotEmpty().MaximumLength(50).WithName("Fatura numarası");
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true).WithName("Tutar");
        RuleFor(x => x.Currency).IsInEnum().WithName("Para birimi");
        RuleFor(x => x.IssueDate).NotEmpty().WithName("Düzenleme tarihi");
        RuleFor(x => x.DueDate).NotEmpty().GreaterThanOrEqualTo(x => x.IssueDate)
            .WithMessage("Vade tarihi düzenleme tarihinden önce olamaz.").WithName("Vade tarihi");
    }
}
