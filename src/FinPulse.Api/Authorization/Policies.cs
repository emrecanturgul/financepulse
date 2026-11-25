namespace FinPulse.Api.Authorization;

// Policy names in one place so endpoints never repeat a string.
internal static class Policies
{
    // Changes data: users, categories, transactions. Viewers can only read.
    public const string Manager = "Manager";
}

internal static class RateLimitPolicies
{
    // Per-IP budget for the anonymous sign-in endpoints.
    public const string Auth = "auth";
}
