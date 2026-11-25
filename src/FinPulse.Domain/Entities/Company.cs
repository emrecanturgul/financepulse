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

    private static string? NormalizeTaxNumber(string? taxNumber) =>
        string.IsNullOrWhiteSpace(taxNumber) ? null : taxNumber.Trim();
}
