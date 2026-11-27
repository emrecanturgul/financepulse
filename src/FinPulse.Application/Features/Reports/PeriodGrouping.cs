namespace FinPulse.Application.Features.Reports;

public enum PeriodGrouping
{
    Month = 1,
    Week,
    Day,
}

public static class PeriodGroupingParser
{
    // Null means "not given" (default month); unknown text gives null with false.
    public static bool TryParse(string? text, out PeriodGrouping grouping)
    {
        grouping = PeriodGrouping.Month;
        if (text is null) return true;
        return Enum.TryParse(text, ignoreCase: true, out grouping)
               && Enum.IsDefined(grouping)
               && !int.TryParse(text, out _);
    }
}
