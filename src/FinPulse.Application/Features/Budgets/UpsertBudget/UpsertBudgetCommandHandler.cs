using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FluentValidation;
using FluentValidation.Results;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.Budgets.UpsertBudget;

internal sealed class UpsertBudgetCommandHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<UpsertBudgetCommand, BudgetResponse>
{
    public async Task<BudgetResponse> Handle(UpsertBudgetCommand request, CancellationToken cancellationToken)
    {
        var category = await db.Categories
            .SingleOrDefaultAsync(c => c.Id == request.CategoryId && c.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Kategori bulunamadı.");

        // Needs the stored category, so it cannot live in the validator; reported as a field error like the others.
        if (category.Type != CategoryType.Expense)
            throw new ValidationException([new ValidationFailure("CategoryId", "Bütçe yalnızca gider kategorileri için belirlenebilir.")]);

        var month = MonthText.ResolveOrCurrent(request.Month, timeProvider);

        var budget = await db.Budgets.SingleOrDefaultAsync(
            b => b.CompanyId == currentUser.CompanyId && b.CategoryId == category.Id && b.Month == month, cancellationToken);

        if (budget is null)
        {
            budget = new Budget(category, month, request.Amount, timeProvider.GetUtcNow());
            db.Budgets.Add(budget);
        }
        else
        {
            budget.ChangeAmount(request.Amount);
        }

        await db.SaveChangesAsync(cancellationToken);
        return BudgetResponse.From(budget, category.Name);
    }
}
