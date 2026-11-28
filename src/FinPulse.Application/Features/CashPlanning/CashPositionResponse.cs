using FinPulse.Domain.Entities;

namespace FinPulse.Application.Features.CashPlanning;

// Balance and date are null until the manager enters them; the cash calendar (task 91a) starts from this point.
public sealed record CashPositionResponse(decimal? OpeningBalance, DateOnly? OpeningBalanceDate, decimal MinimumCashBuffer)
{
    public static CashPositionResponse From(Company company) =>
        new(company.OpeningBalance, company.OpeningBalanceDate, company.MinimumCashBuffer);
}
