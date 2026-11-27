namespace FinPulse.Domain.Enums;

// Customer invoices are money coming in (collections), supplier invoices money going out.
// Starts at 1 so an unset value (0) is rejected.
public enum CounterpartyKind
{
    Customer = 1,
    Supplier = 2
}
