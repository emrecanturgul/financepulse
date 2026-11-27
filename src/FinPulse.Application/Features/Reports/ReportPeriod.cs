namespace FinPulse.Application.Features.Reports;

// Shared date-range rules of both report queries, pure so they can be unit-tested.
public static class ReportPeriod
{
    public const int MaxYears = 5;

    // Default: 12 calendar months ending in the month of `to` (to = today unless given).
    public static (DateOnly From, DateOnly To) Resolve(DateOnly? from, DateOnly? to, DateOnly today)
    {
        var resolvedTo = to ?? today;
        var resolvedFrom = from ?? new DateOnly(resolvedTo.Year, resolvedTo.Month, 1).AddMonths(-11);
        return (resolvedFrom, resolvedTo);
    }

    public static bool IsWithinLimit(DateOnly from, DateOnly to) => to <= from.AddYears(MaxYears);
}
