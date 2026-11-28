namespace FinPulse.Application.Common;

// Every date in the app is a Turkish business date; the UTC date is a day behind between 00:00 and 03:00 local time.
public static class TurkeyDate
{
    public static readonly TimeZoneInfo TimeZone = LoadTimeZone();

    public static DateOnly GetTurkeyToday(this TimeProvider timeProvider) =>
        DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(timeProvider.GetUtcNow(), TimeZone).DateTime);

    private static TimeZoneInfo LoadTimeZone()
    {
        try
        {
            return TimeZoneInfo.FindSystemTimeZoneById("Europe/Istanbul");
        }
        catch (TimeZoneNotFoundException)
        {
            // Slim container images may ship without tzdata; Türkiye has been fixed at UTC+3 without DST since 2016.
            return TimeZoneInfo.CreateCustomTimeZone("Europe/Istanbul", TimeSpan.FromHours(3), "Türkiye", "Türkiye");
        }
    }
}
