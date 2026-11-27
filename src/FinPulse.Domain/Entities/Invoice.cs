using FinPulse.Domain.ValueObjects;

namespace FinPulse.Domain.Entities;

// An invoice with its due date and, once settled, the payment date (task 39d). The gap between the two is the raw
// material of the collection-delay model (task 101c): how late does this customer usually pay?
public sealed class Invoice
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    // In or out follows the counterparty: customer invoices are collections, supplier invoices payments.
    public Guid CounterpartyId { get; private set; }
    public string Number { get; private set; } = null!;
    public Money Amount { get; private set; } = null!;
    public DateOnly IssueDate { get; private set; }
    public DateOnly DueDate { get; private set; }
    public DateOnly? PaidDate { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // Computed, not stored, so it can never disagree with the two dates. Negative = paid early.
    public int? DelayDays => PaidDate is { } paid ? paid.DayNumber - DueDate.DayNumber : null;

    // For EF Core materialization only.
    private Invoice() { }

    // Takes the Counterparty itself so CompanyId and CounterpartyId cannot come from different companies.
    public Invoice(
        Counterparty counterparty,
        string number,
        Money amount,
        DateOnly issueDate,
        DateOnly dueDate,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(counterparty);
        ArgumentNullException.ThrowIfNull(amount);

        if (string.IsNullOrWhiteSpace(number))
            throw new ArgumentException("Invoice number is required.", nameof(number));

        if (amount.Amount == 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Invoice amount must be greater than zero.");

        if (issueDate == default)
            throw new ArgumentException("Issue date is required.", nameof(issueDate));

        if (dueDate < issueDate)
            throw new ArgumentException("Due date cannot be before the issue date.", nameof(dueDate));

        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        Id = Guid.CreateVersion7();
        CompanyId = counterparty.CompanyId;
        CounterpartyId = counterparty.Id;
        Number = number.Trim();
        Amount = amount;
        IssueDate = issueDate;
        DueDate = dueDate;
        CreatedAt = createdAt;
    }

    public void MarkPaid(DateOnly paidDate)
    {
        // Paying twice would silently overwrite the real delay history the model learns from.
        if (PaidDate is not null)
            throw new InvalidOperationException("Invoice is already paid.");

        if (paidDate < IssueDate)
            throw new ArgumentException("Payment cannot be before the issue date.", nameof(paidDate));

        PaidDate = paidDate;
    }
}
