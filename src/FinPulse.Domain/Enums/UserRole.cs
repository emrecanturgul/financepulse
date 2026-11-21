namespace FinPulse.Domain.Enums;

// Starts at 1 so a missing role never defaults to Manager.
public enum UserRole
{
    Manager = 1,
    Viewer = 2
}
