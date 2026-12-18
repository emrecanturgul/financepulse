using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Abstractions.Realtime;
using FinPulse.Application.Exceptions;
using FinPulse.Application.Features.Budgets;
using FinPulse.Application.Features.ExchangeRates;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace FinPulse.Application.Features.Transactions.CreateTransaction;

internal sealed class CreateTransactionCommandHandler(
    IAppDbContext db,
    ICurrentUser currentUser,
    ExchangeRateLookup rateLookup,
    TimeProvider timeProvider,
    IRealtimeNotifier notifier,
    ILogger<CreateTransactionCommandHandler> logger) : IRequestHandler<CreateTransactionCommand, TransactionResponse>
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

        // The transaction is saved; nothing after this point may fail the request.
        await RealtimeSafety.TrySendAsync(() => NotifyBudgetThresholdAsync(category, transaction, cancellationToken), logger, "budgetThresholdCrossed");

        return new TransactionResponse(
            transaction.Id, transaction.Date, category.Id, category.Name, category.Type,
            transaction.Amount.Amount, transaction.Amount.Currency, transaction.AmountTry,
            transaction.ExchangeRateUsed, transaction.Description);
    }

    // Only expense categories have budgets. The month is the transaction's own month (it can be a past one).
    private async Task NotifyBudgetThresholdAsync(Category category, Transaction transaction, CancellationToken cancellationToken)
    {
        if (category.Type != CategoryType.Expense)
            return;

        var month = new DateOnly(transaction.Date.Year, transaction.Date.Month, 1);
        var budget = await db.Budgets.AsNoTracking()
            .SingleOrDefaultAsync(b => b.CompanyId == category.CompanyId && b.CategoryId == category.Id && b.Month == month, cancellationToken);
        if (budget is null)
            return;

        // The new transaction is already saved, so the month's total includes it; "before" is that total minus it.
        var spent = await db.Transactions.AsNoTracking()
            .InMonth(category.CompanyId, month)
            .Where(t => t.CategoryId == category.Id)
            .SumAsync(t => t.AmountTry, cancellationToken);

        if (BudgetUsageMath.CrossedThreshold(budget.Amount, spent - transaction.AmountTry, spent) is not { } threshold)
            return;

        await notifier.BudgetThresholdCrossedAsync(
            category.CompanyId,
            new BudgetThresholdCrossedMessage(budget.Id, category.Id, category.Name, MonthText.Format(month), threshold,
                budget.Amount, spent, BudgetUsageMath.Usage(spent, budget.Amount)),
            cancellationToken);
    }
}
