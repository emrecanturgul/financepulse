using System.Globalization;

namespace FinPulse.Application.Features.Reports;

// Pure inflation math for real-value reports: an amount dated in month m is worth amount * CPI(base) / CPI(m)
// in money of the base month. Kept free of EF so it can be unit-tested with hand-checked numbers.
public sealed class CpiScale
{
    private readonly SortedDictionary<DateOnly, decimal> _cpi;

    // `cpiByMonth` keys are first days of months; at least one value is required.
    public CpiScale(IReadOnlyDictionary<DateOnly, decimal> cpiByMonth)
    {
        ArgumentNullException.ThrowIfNull(cpiByMonth);
        if (cpiByMonth.Count == 0)
            throw new ArgumentException("At least one CPI value is required.", nameof(cpiByMonth));
        if (cpiByMonth.Any(x => x.Value <= 0))
            throw new ArgumentException("CPI values must be positive.", nameof(cpiByMonth));

        _cpi = new SortedDictionary<DateOnly, decimal>(cpiByMonth.ToDictionary(x => FirstOfMonth(x.Key), x => x.Value));
        BaseMonth = _cpi.Keys.Max();
    }

    // The latest month that has a CPI value; money is expressed in this month's prices.
    public DateOnly BaseMonth { get; }

    public string BaseMonthText => MonthText(BaseMonth);

    public bool HasOwnValue(DateOnly date) => _cpi.ContainsKey(FirstOfMonth(date));

    // Months after the base (CPI is published early the next month) use the latest value, so their factor is 1.
    // A gap inside the history uses the nearest earlier month; before the first value, the first value.
    public decimal FactorFor(DateOnly date)
    {
        var month = FirstOfMonth(date);
        if (month >= BaseMonth)
            return 1m;

        return _cpi[BaseMonth] / ValueOnOrBefore(month);
    }

    // "YYYY-MM" of every month in [from, to] that has no CPI value of its own, for the response flag.
    public IReadOnlyList<string> MonthsWithoutOwnValue(DateOnly from, DateOnly to)
    {
        var months = new List<string>();
        for (var month = FirstOfMonth(from); month <= to; month = month.AddMonths(1))
        {
            if (!_cpi.ContainsKey(month))
                months.Add(MonthText(month));
        }

        return months;
    }

    // Rounding happens once, on the finished sum, never per row: per-row rounding accumulates cent errors.
    public static decimal Round(decimal amount) => Math.Round(amount, 2, MidpointRounding.AwayFromZero);

    private decimal ValueOnOrBefore(DateOnly month)
    {
        decimal? found = null;
        foreach (var (key, value) in _cpi)
        {
            if (key > month)
                return found ?? value;
            found = value;
        }

        return found!.Value;
    }

    private static DateOnly FirstOfMonth(DateOnly date) => new(date.Year, date.Month, 1);

    private static string MonthText(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);
}
