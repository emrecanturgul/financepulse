using System.Globalization;
using FinPulse.Application.Common;

namespace FinPulse.UnitTests.Application;

public sealed class TurkeyDateTests
{
    [Theory]
    // 22:30 UTC is already 01:30 the next day in Türkiye: the case the UTC date got wrong.
    [InlineData("2026-11-27T22:30:00Z", "2026-11-28")]
    [InlineData("2026-11-27T20:59:59Z", "2026-11-27")]
    [InlineData("2026-11-27T21:00:00Z", "2026-11-28")]
    // New Year's Eve: the Turkish year changes three hours before the UTC year.
    [InlineData("2026-12-31T21:00:00Z", "2027-01-01")]
    // Mid-summer: no DST shift, still UTC+3.
    [InlineData("2026-07-15T21:30:00Z", "2026-07-16")]
    public void Today_is_the_date_in_Türkiye(string utcNow, string expected)
    {
        var clock = new ManualTimeProvider(DateTimeOffset.Parse(utcNow, CultureInfo.InvariantCulture));

        Assert.Equal(DateOnly.Parse(expected, CultureInfo.InvariantCulture), clock.GetTurkeyToday());
    }
}
