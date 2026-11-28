using FinPulse.Domain.Entities;
using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Application.Features.CashPlanning;

public sealed record PlannedCashFlowResponse(
    Guid Id,
    Guid CategoryId,
    string CategoryName,
    CategoryType Type,
    string Description,
    decimal Amount,
    CurrencyCode Currency,
    RecurrenceFrequency Frequency,
    DateOnly StartDate,
    DateOnly? EndDate)
{
    public static PlannedCashFlowResponse From(PlannedCashFlow plan, Category category) =>
        new(plan.Id, category.Id, category.Name, category.Type, plan.Description, plan.Amount.Amount, plan.Amount.Currency,
            plan.Frequency, plan.StartDate, plan.EndDate);
}

// One expanded due date of a planned item.
public sealed record UpcomingCashFlowResponse(
    Guid PlannedCashFlowId,
    DateOnly Date,
    string Description,
    string CategoryName,
    CategoryType Type,
    decimal Amount,
    CurrencyCode Currency);
