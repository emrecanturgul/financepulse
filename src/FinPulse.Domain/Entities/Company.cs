using FinPulse.Domain.ValueObjects;

namespace FinPulse.Domain.Entities;

public sealed class Company
{
    public Guid Id { get; private set; }
    public string Name { get; private set; } = null!;
    public string? TaxNumber { get; private set; }

    // Reporting currency is fixed; FX amounts are always converted into it.
    public CurrencyCode BaseCurrency { get; private set; } = CurrencyCode.TRY;

    public DateTimeOffset CreatedAt { get; private set; }

    // Starting point of the cash calendar (task 39a): the bank balance on a known date, in TRY.
    // Null until the manager enters it; without it only flows can be projected, not the balance itself.
    public decimal? OpeningBalance { get; private set; }
    public DateOnly? OpeningBalanceDate { get; private set; }

    // The lowest balance the manager is comfortable with; the "cash runs short" date is when the projection crosses it.
    public decimal MinimumCashBuffer { get; private set; }

    // For EF Core materialization only.
    private Company() { }

    public Company(string name, string? taxNumber, DateTimeOffset createdAt)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Company name is required.", nameof(name));

        // A non-zero offset means the caller used local time instead of UTC.
        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        // Version 7 GUIDs are time-ordered, so inserts do not fragment the primary key index.
        Id = Guid.CreateVersion7();
        Name = name.Trim();
        TaxNumber = NormalizeTaxNumber(taxNumber);
        CreatedAt = createdAt;
    }

    // Base currency and creation time are not editable: every stored TRY amount depends on the first.
    public void UpdateDetails(string name, string? taxNumber)
    {
        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Company name is required.", nameof(name));

        Name = name.Trim();
        TaxNumber = NormalizeTaxNumber(taxNumber);
    }

    // The balance may be negative (an overdraft is a real starting point); the buffer may not.
    public void SetCashPosition(decimal openingBalance, DateOnly asOf, decimal minimumCashBuffer)
    {
        if (asOf == default)
            throw new ArgumentException("Balance date is required.", nameof(asOf));

        if (minimumCashBuffer < 0)
            throw new ArgumentOutOfRangeException(nameof(minimumCashBuffer), minimumCashBuffer, "Cash buffer cannot be negative.");

        OpeningBalance = Math.Round(openingBalance, 2, MidpointRounding.AwayFromZero);
        OpeningBalanceDate = asOf;
        MinimumCashBuffer = Math.Round(minimumCashBuffer, 2, MidpointRounding.AwayFromZero);
    }

    private static string? NormalizeTaxNumber(string? taxNumber) =>
        string.IsNullOrWhiteSpace(taxNumber) ? null : taxNumber.Trim();
}
