using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Transactions.CreateTransaction;

internal sealed class CreateTransactionCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ExchangeRateLookup rateLookup,
    TimeProvider timeProvider) : IRequestHandler<CreateTransactionCommand, TransactionResponse>
{
    public async Task<TransactionResponse> Handle(CreateTransactionCommand request, CancellationToken cancellationToken)
    {
        // The category must belong to the caller's company; the Transaction constructor then copies its CompanyId.
        var category = await db.Categories
            .SingleOrDefaultAsync(c => c.Id == request.CategoryId && c.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Kategori bulunamadı.");

        decimal? rateUsed = null;
        if (request.Currency != CurrencyCode.TRY)
        {
            // Selling rate on or before the date: the same rule as the demo data, and the conservative side for payments.
            var rate = await rateLookup.FindOnOrBeforeAsync(request.Currency, request.Date, cancellationToken)
                ?? throw new ConflictException("Bu tarih için kur bulunamadı; dövizli işlem kaydedilemiyor.");
            rateUsed = rate.SellingRate;
        }

        var transaction = new Transaction(
            category,
            request.Date,
            new Money(request.Amount, request.Currency),
            rateUsed,
            request.Description,
            timeProvider.GetUtcNow());

        db.Transactions.Add(transaction);
        await db.SaveChangesAsync(cancellationToken);

        return new TransactionResponse(
            transaction.Id, transaction.Date, category.Id, category.Name, category.Type,
            transaction.Amount.Amount, transaction.Amount.Currency, transaction.AmountTry,
            transaction.ExchangeRateUsed, transaction.Description);
    }
}
