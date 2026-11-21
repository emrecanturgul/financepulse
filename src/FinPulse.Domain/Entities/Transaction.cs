using FinPulse.Domain.ValueObjects;

namespace FinPulse.Domain.Entities;

public sealed class Transaction
{
    public Guid Id { get; private set; }
    public Guid CompanyId { get; private set; }
    public Guid CategoryId { get; private set; }
    public DateOnly Date { get; private set; }
    public Money Amount { get; private set; } = null!;

    // Snapshot at transaction date; never recalculated with today's rate.
    public decimal AmountTry { get; private set; }
    public decimal? ExchangeRateUsed { get; private set; }

    public string? Description { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }

    // For EF Core materialization only.
    private Transaction() { }

    // Takes the Category itself so CompanyId and CategoryId cannot come from different companies.
    public Transaction(
        Category category,
        DateOnly date,
        Money amount,
        decimal? exchangeRateUsed,
        string? description,
        DateTimeOffset createdAt)
    {
        ArgumentNullException.ThrowIfNull(category);
        ArgumentNullException.ThrowIfNull(amount);

        if (date == default)
            throw new ArgumentException("Date is required.", nameof(date));

        // Money allows zero (e.g. empty totals), but a zero-value transaction is meaningless.
        if (amount.Amount == 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Transaction amount must be greater than zero.");

        if (createdAt.Offset != TimeSpan.Zero)
            throw new ArgumentException("CreatedAt must be UTC.", nameof(createdAt));

        if (amount.Currency == CurrencyCode.TRY)
        {
            if (exchangeRateUsed is not null)
                throw new ArgumentException("TRY transactions must not have an exchange rate.", nameof(exchangeRateUsed));

            AmountTry = amount.Amount;
        }
        else
        {
            if (exchangeRateUsed is not > 0)
                throw new ArgumentOutOfRangeException(nameof(exchangeRateUsed), exchangeRateUsed, "Foreign currency transactions need a positive exchange rate.");

            // Computed here, not passed in, so AmountTry can never disagree with Amount x rate.
            AmountTry = Math.Round(amount.Amount * exchangeRateUsed.Value, 2, MidpointRounding.AwayFromZero);
        }

        Id = Guid.CreateVersion7();
        CompanyId = category.CompanyId;
        CategoryId = category.Id;
        Date = date;
        Amount = amount;
        ExchangeRateUsed = exchangeRateUsed;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        CreatedAt = createdAt;
    }
}
