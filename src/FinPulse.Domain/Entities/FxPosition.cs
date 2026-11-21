using FinPulse.Domain.Enums;
using FinPulse.Domain.ValueObjects;

namespace FinPulse.Domain.Entities;

// TRY value is not stored: open positions are revalued with the current rate on every request (task 58).
public sealed class FxPosition
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public FxPositionKind Kind { get; private set; }
    public Money Amount { get; private set; } = null!;
    public string? Counterparty { get; private set; }
    public DateOnly? DueDate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // For EF Core materialization only.
    private FxPosition() { }

    public FxPosition(
        Guid companyId,
        FxPositionKind kind,
        Money amount,
        string? counterparty,
        DateOnly? dueDate,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(amount);

        if (companyId == Guid.Empty)
            throw new ArgumentException("CompanyId is required.", nameof(companyId));

        if (!Enum.IsDefined(kind))
            throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown position kind.");

        // A TRY position carries no FX risk, so it does not belong here.
        if (amount.Currency == CurrencyCode.TRY)
            throw new ArgumentException("FX positions must be in a foreign currency.", nameof(amount));

        if (amount.Amount == 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Position amount must be greater than zero.");

        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        Id = Guid.CreateVersion7();
        CompanyId = companyId;
        Kind = kind;
        Amount = amount;
        Counterparty = string.IsNullOrWhiteSpace(counterparty) ? null : counterparty.Trim();
        DueDate = dueDate;
        CreatedAt = createdAt;
    }
}
