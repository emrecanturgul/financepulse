namespace FinPulse.Application.Features.Reports;

public enum ReportValuation
{
    Nominal = 1,
    Real,
}

public static class ReportValuationParser
{
    // Null means "not given" (default nominal); unknown text gives false.
    public static bool TryParse(string? text, out ReportValuation valuation)
    {
        valuation = ReportValuation.Nominal;
        if (text is null) return true;
        return Enum.TryParse(text, ignoreCase: true, out valuation)
               && Enum.IsDefined(valuation)
               && !int.TryParse(text, out _);
    }

    public static string ToText(ReportValuation valuation) => valuation.ToString().ToLowerInvariant();
}
