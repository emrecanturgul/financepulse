using FinPulse.Domain.Enums;

namespace FinPulse.Domain.Entities;

// A customer or supplier the company invoices or is invoiced by (task 39d).
public sealed class Counterparty
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public string Name { get; private set; } = null!;
    public CounterpartyKind Kind { get; private set; }
    public string? TaxNumber { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // For EF Core materialization only.
    private Counterparty() { }

    public Counterparty(Guid companyId, string name, CounterpartyKind kind, string? taxNumber, DateTimeOffset createdAt)
    {
        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId is required.", nameof(companyId));

        if (string.IsNullOrWhiteSpace(name))
            throw new ArgumentException("Counterparty name is required.", nameof(name));

        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown counterparty kind.");

        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        Id = Guid.CreateVersion7();
        CompanyId = companyId;
        Name = name.Trim();
        Kind = kind;
        TaxNumber = string.IsNullOrWhiteSpace(taxNumber) ? null : taxNumber.Trim();
        CreatedAt = createdAt;
    }
}
