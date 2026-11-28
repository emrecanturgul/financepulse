using System.Globalization;
using FinPulse.Application.Common;

namespace FinPulse.Application.Features.Budgets;

// Budgets are keyed by month; the API speaks "YYYY-MM" and the database stores the first day of the month.
public static class MonthText
{
    public static bool TryParse(string? text, out DateOnly firstDay)
    {
        firstDay = default;
        return text is not null
            && DateOnly.TryParseExact(text + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out firstDay);
    }

    public static string Format(DateOnly month) => month.ToString("yyyy-MM", CultureInfo.InvariantCulture);

    // Missing month means the current one; invalid text must already have been rejected by the validator.
    public static DateOnly ResolveOrCurrent(string? text, TimeProvider timeProvider)
    {
        if (TryParse(text, out var parsed))
            return parsed;

        var today = timeProvider.GetTurkeyToday();
        return new DateOnly(today.Year, today.Month, 1);
    }
}
