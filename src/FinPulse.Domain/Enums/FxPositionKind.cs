namespace FinPulse.Domain.Enums;

// Starts at 1 so an unset value (0) is rejected rather than read as Liability.
public enum FxPositionKind
{
    Liability = 1,
    Asset = 2
}
