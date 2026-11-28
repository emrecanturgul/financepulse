using FinPulse.Application.Abstractions;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Exceptions;
using FinPulse.Domain.Entities;
using FinPulse.Domain.ValueObjects;
using Microsoft.EntityFrameworkCore;

namespace FinPulse.Application.Features.CashPlanning.CreatePlannedCashFlow;

internal sealed class CreatePlannedCashFlowCommandHandler(IAppDbContext db, ICurrentUser currentUser, TimeProvider timeProvider)
    : IRequestHandler<CreatePlannedCashFlowCommand, PlannedCashFlowResponse>
{
    public async Task<PlannedCashFlowResponse> Handle(CreatePlannedCashFlowCommand request, CancellationToken cancellationToken)
    {
        // Same tenant check as transactions: only the caller's own categories, others look missing.
        var category = await db.Categories
            .SingleOrDefaultAsync(c => c.Id == request.CategoryId && c.CompanyId == currentUser.CompanyId, cancellationToken)
            ?? throw new NotFoundException("Kategori bulunamadı.");

        var plan = new PlannedCashFlow(
            category,
            request.Description,
            new Money(request.Amount, request.Currency),
            request.Frequency,
            request.StartDate,
            request.EndDate,
            timeProvider.GetUtcNow());

        db.PlannedCashFlows.Add(plan);
        await db.SaveChangesAsync(cancellationToken);

        return PlannedCashFlowResponse.From(plan, category);
    }
}
