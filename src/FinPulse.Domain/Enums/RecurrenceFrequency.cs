namespace FinPulse.Domain.Enums;

// Starts at 1 so an unset value (0) is rejected rather than read as a one-off.
public enum RecurrenceFrequency
{
    Once = 1,
    Weekly = 2,
    Monthly = 3,
    Yearly = 4
}
