using FinPulse.Application.Common;
using FluentValidation;

namespace FinPulse.Application.Features.Transactions.CreateTransaction;

internal sealed class CreateTransactionCommandValidator : AbstractValidator<CreateTransactionCommand>
{
    public CreateTransactionCommandValidator(TimeProvider timeProvider)
    {
        RuleFor(x => x.CategoryId).NotEmpty().WithName("Kategori");
        RuleFor(x => x.Date)
            .NotEmpty()
            // A future date would need a future rate; planned payments are a separate feature (task 39b).
            .Must(date => date <= timeProvider.GetTurkeyToday())
            .WithMessage("İşlem tarihi gelecekte olamaz.")
            .WithName("Tarih");
        RuleFor(x => x.Amount).GreaterThan(0).PrecisionScale(18, 2, ignoreTrailingZeros: true).WithName("Tutar");
        RuleFor(x => x.Currency).IsInEnum().WithName("Para birimi");
        RuleFor(x => x.Description).MaximumLength(500).WithName("Açıklama");
    }
}
