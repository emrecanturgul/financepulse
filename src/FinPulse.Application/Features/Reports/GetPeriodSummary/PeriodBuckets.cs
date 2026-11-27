namespace FinPulse.Application.Features.Reports.GetPeriodSummary;

// Bucket arithmetic on the small per-day result; pure and static so it is easy to unit-test.
public static class PeriodBuckets
{
    public static IReadOnlyList<PeriodBucket> Build(
        DateOnly from, DateOnly to, PeriodGrouping groupBy, IEnumerable<DailyTotal> days)
    {
        var buckets = new List<PeriodBucket>();
        var sorted = days.Where(d => d.Date >= from && d.Date <= to).OrderBy(d => d.Date).ToList();
        var index = 0;

        for (var start = from; start <= to;)
        {
            // Bucket ends are clipped to the requested range at both edges.
            var naturalEnd = NaturalEnd(start, groupBy);
            var end = naturalEnd < to ? naturalEnd : to;

            decimal income = 0, expense = 0;
            while (index < sorted.Count && sorted[index].Date <= end)
            {
                income += sorted[index].Income;
                expense += sorted[index].Expense;
                index++;
            }

            buckets.Add(new PeriodBucket(start, end, income, expense, income - expense));
            start = end.AddDays(1);
        }

        return buckets;
    }

    // Last day of the month or of the Monday-based week that contains `start`.
    public static DateOnly NaturalEnd(DateOnly start, PeriodGrouping groupBy) => groupBy switch
    {
        PeriodGrouping.Day => start,
        PeriodGrouping.Week => start.AddDays(DaysUntilSunday(start)),
        PeriodGrouping.Month => new DateOnly(start.Year, start.Month, DateTime.DaysInMonth(start.Year, start.Month)),
        _ => throw new ArgumentOutOfRangeException(nameof(groupBy), groupBy, null),
    };

    private static int DaysUntilSunday(DateOnly date) => ((int)DayOfWeek.Sunday - (int)date.DayOfWeek + 7) % 7;
}
