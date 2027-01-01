using FinPulse.Application.Common;

namespace FinPulse.Application.Features.Forecasting;

// Net cash flow (income minus expense) of one day, in TRY.
public sealed record DailyCashFlow(DateOnly Date, decimal Net);

// One value per business day. From and To are calendar dates, so the series knows which period it covers
// even when that period starts or ends on a weekend.
public sealed record CashFlowSeries(DateOnly From, DateOnly To, IReadOnlyList<DailyCashFlow> Days)
{
    // Calendar days, as agreed for the project: about 21, 42 and 63 business days.
    public static readonly IReadOnlyList<int> HorizonDays = [30, 60, 90];

    public static CashFlowSeries Build(IEnumerable<DailyCashFlow> flows, DateOnly from, DateOnly to)
    {
        if (to < from)
            throw new ArgumentOutOfRangeException(nameof(to), to, "The series cannot end before it starts.");

        // Weekend and holiday flows move to the next business day; dropping them would lose money from the totals.
        var netByDay = flows
            .GroupBy(flow => TurkishBusinessCalendar.OnOrAfter(flow.Date))
            .ToDictionary(group => group.Key, group => group.Sum(flow => flow.Net));

        // A business day without transactions is a real observation of zero, not a missing value.
        var days = new List<DailyCashFlow>();
        for (var date = from; date <= to; date = date.AddDays(1))
        {
            if (TurkishBusinessCalendar.IsBusinessDay(date))
                days.Add(new DailyCashFlow(date, netByDay.GetValueOrDefault(date)));
        }

        return new CashFlowSeries(from, to, days);
    }

    // Total of the calendar days after the origin; the origin itself is already known when a forecast is made.
    // Null when the series does not cover the whole period, so a partial sum is never taken for the target.
    public decimal? TotalAfter(DateOnly origin, int calendarDays)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(calendarDays);

        var end = origin.AddDays(calendarDays);
        if (origin.AddDays(1) < From || end > To)
            return null;

        return Days.Where(day => day.Date > origin && day.Date <= end).Sum(day => day.Net);
    }
}
