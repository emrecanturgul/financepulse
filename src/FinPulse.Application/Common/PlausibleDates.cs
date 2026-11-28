namespace FinPulse.Application.Common;

// Planning dates far outside a company's life are typos or abuse; bounding them keeps date math away from
// DateOnly.MinValue/MaxValue and caps how much a recurrence can be expanded.
public static class PlausibleDates
{
    public static readonly DateOnly Min = new(2000, 1, 1);
    public static readonly DateOnly Max = new(2100, 12, 31);

    public const string Message = "Tarih 2000 ile 2100 yılları arasında olmalıdır.";

    public static bool Contains(DateOnly date) => date >= Min && date <= Max;
}
