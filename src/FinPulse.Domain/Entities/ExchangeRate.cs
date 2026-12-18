using FinPulse.Domain.ValueObjects;

namespace FinPulse.Domain.Entities;

// Shared reference data, so there is no CompanyId. (Currency, Date) is unique (enforced in task 23).
public sealed class ExchangeRate
{
    // Database-generated identity; stays 0 until saved.
    public long Id { get; private set; }

    public CurrencyCode Currency { get; private set; }
    public DateOnly Date { get; private set; }
    public decimal BuyingRate { get; private set; }
    public decimal SellingRate { get; private set; }
    public string Source { get; private set; } = null!;

    // For EF Core materialization only.
    private ExchangeRate() { }

    public ExchangeRate(CurrencyCode currency, DateOnly date, decimal buyingRate, decimal sellingRate, string source)
    {
        if (!Enum.IsDefined(currency))
            throw new ArgumentOutOfRangeException(nameof(currency), currency, "Unknown currency.");

        // Rates are quoted against TRY, so a TRY/TRY rate is meaningless.
        if (currency == CurrencyCode.TRY)
            throw new ArgumentException("Exchange rates are stored for foreign currencies only.", nameof(currency));

        if (date == default)
            throw new ArgumentException("Date is required.", nameof(date));

        if (buyingRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(buyingRate), buyingRate, "Buying rate must be positive.");

        // Catches swapped EVDS columns (A = buying, S = selling): the bank always sells higher.
        if (sellingRate < buyingRate)
            throw new ArgumentOutOfRangeException(nameof(sellingRate), sellingRate, "Selling rate cannot be below buying rate.");

        if (string.IsNullOrWhiteSpace(source))
            throw new ArgumentException("Source is required.", nameof(source));

        Currency = currency;
        Date = date;
        BuyingRate = buyingRate;
        SellingRate = sellingRate;
        Source = source.Trim();
    }

    // Only the demo ticker moves a stored rate; a published TCMB rate never changes.
    public void ChangeRates(decimal buyingRate, decimal sellingRate)
    {
        if (buyingRate <= 0)
            throw new ArgumentOutOfRangeException(nameof(buyingRate), buyingRate, "Buying rate must be positive.");

        if (sellingRate < buyingRate)
            throw new ArgumentOutOfRangeException(nameof(sellingRate), sellingRate, "Selling rate cannot be below buying rate.");

        BuyingRate = buyingRate;
        SellingRate = sellingRate;
    }
}
