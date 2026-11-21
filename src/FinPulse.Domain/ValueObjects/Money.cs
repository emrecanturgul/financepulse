using System.Globalization;

namespace FinPulse.Domain.ValueObjects;

// Non-positional record: get-only properties block `with { Amount = -5 }` from bypassing validation.
public sealed record Money
{
    public decimal Amount { get; }
    public CurrencyCode Currency { get; }

    public Money(decimal amount, CurrencyCode currency)
    {
        // Direction comes from the category, so a negative amount is always a bug.
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "Amount cannot be negative.");

        // Enums accept any int cast, e.g. (CurrencyCode)99.
        if (!Enum.IsDefined(currency))
            throw new ArgumentOutOfRangeException(nameof(currency), currency, "Unknown currency.");

        Amount = amount;
        Currency = currency;
    }

    public static Money Zero(CurrencyCode currency) => new(0m, currency);

    public Money Add(Money other)
    {
        ArgumentNullException.ThrowIfNull(other);

        // Mixing currencies needs an exchange rate, which the domain must not guess.
        if (other.Currency != Currency)
            throw new InvalidOperationException($"Cannot add {other.Currency} to {Currency}.");

        return new Money(Amount + other.Amount, Currency);
    }

    public override string ToString() =>
        $"{Amount.ToString("0.00", CultureInfo.InvariantCulture)} {Currency}";
}
