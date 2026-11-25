namespace FinPulse.Application.Abstractions.Authentication;

// One place for claim names: Infrastructure writes them into the token, Api reads them back.
public static class FinPulseClaimTypes
{
    public const string UserId = "sub";
    public const string Email = "email";
    public const string CompanyId = "company_id";
    public const string Role = "role";
}
