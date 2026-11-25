namespace FinPulse.DemoData.Generation;

// Fixed-date public holidays only. Religious holidays move every year and are left out on purpose;
// the demo only needs a plausible calendar, not an official one.
public static class TurkishBusinessCalendar
{
    private static readonly (int Month, int Day)[] FixedHolidays =
    [
        (1, 1), (4, 23), (5, 1), (5, 19), (7, 15), (8, 30), (10, 29),
    ];

    public static bool IsBusinessDay(DateOnly date) =>
        date.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday)
        && !FixedHolidays.Contains((date.Month, date.Day));

    public static DateOnly OnOrAfter(DateOnly date)
    {
        while (!IsBusinessDay(date))
            date = date.AddDays(1);

        return date;
    }

    public static DateOnly LastBusinessDayOfMonth(int year, int month)
    {
        var date = new DateOnly(year, month, DateTime.DaysInMonth(year, month));
        while (!IsBusinessDay(date))
            date = date.AddDays(-1);

        return date;
    }
}
