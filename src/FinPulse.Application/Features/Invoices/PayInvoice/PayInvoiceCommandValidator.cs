using FluentValidation;

namespace FinPulse.Application.Features.Invoices.PayInvoice;

internal sealed class PayInvoiceCommandValidator : AbstractValidator<PayInvoiceCommand>
{
    public PayInvoiceCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.Id).NotEmpty().WithName("Fatura");
        RuleFor(x => x.PaidDate)
            .NotEmpty()
            // A payment that has not happened yet would pollute the delay statistics.
            .Must(date => date <= DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime))
            .WithMessage("Ödeme tarihi gelecekte olamaz.")
            .WithName("Ödeme tarihi");
    }
}
