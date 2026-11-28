namespace FinPulse.Domain.Entities;

// Shared reference data (no CompanyId): one monthly consumer price index value. (SeriesCode, Month) is unique.
public sealed class CpiIndexValue
{
    public long Id { get; private set; }

    public string SeriesCode { get; private set; } = null!;

    // First day of the month the index describes.
    public DateOnly Month { get; private set; }

    public decimal Value { get; private set; }
    public string Source { get; private set; } = null!;
    public DateTimeOffset FetchedAt { get; private set; }

    // For EF Core materialization only.
    private CpiIndexValue() { }

    public CpiIndexValue(string seriesCode, DateOnly month, decimal value, string source, DateTimeOffset fetchedAt)
    {
        if (string.IsNullOrWhiteSpace(seriesCode))
            throw new ArgumentException("Series code is required.", nameof(seriesCode));

        if (month.Day != 1)
            throw new ArgumentException("Month must be the first day of the month.", nameof(month));

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source is required.", nameof(source));

        EnsureValid(value, fetchedAt);

        SeriesCode = seriesCode.Trim();
        Month = month;
        Value = value;
        Source = source.Trim();
        FetchedAt = fetchedAt;
    }

    // The office can revise a published index; the import overwrites with the newest value.
    public void Revise(decimal value, DateTimeOffset fetchedAt)
    {
        EnsureValid(value, fetchedAt);
        Value = value;
        FetchedAt = fetchedAt;
    }

    private static void EnsureValid(decimal value, DateTimeOffset fetchedAt)
    {
        // A zero or negative index would break the CPI(base) / CPI(month) division.
        if (value <= 0)
            throw new ArgumentOutOfRangeException(nameof(value), value, "Index value must be positive.");

        if (fetchedAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("FetchedAt must be UTC.", nameof(fetchedAt));
    }
}
