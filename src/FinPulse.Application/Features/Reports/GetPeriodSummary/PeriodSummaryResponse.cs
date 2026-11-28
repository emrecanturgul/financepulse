namespace FinPulse.Application.Features.Reports.GetPeriodSummary;

public sealed record PeriodSummaryResponse(
    DateOnly From,
    DateOnly To,
    string GroupBy,
    PeriodTotals Totals,
    IReadOnlyList<PeriodBucket> Buckets,
    string Valuation,
    string? CpiBaseMonth,
    IReadOnlyList<string> MonthsWithoutCpi);

public sealed record PeriodTotals(decimal Income, decimal Expense, decimal Net);

public sealed record PeriodBucket(DateOnly Start, DateOnly End, decimal Income, decimal Expense, decimal Net);

// One day's sums as aggregated by the database.
public sealed record DailyTotal(DateOnly Date, decimal Income, decimal Expense);
