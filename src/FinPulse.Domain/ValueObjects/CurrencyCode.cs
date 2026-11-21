namespace FinPulse.Domain.ValueObjects;

// Fixed list instead of free text, so a typo like "USDD" cannot compile.
// Starts at 1 so an unset value (0) fails Enum.IsDefined instead of silently becoming TRY.
public enum CurrencyCode
{
    TRY = 1,
    USD = 2,
    EUR = 3
}
