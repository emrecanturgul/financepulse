using System.Security.Claims;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Domain.Enums;

namespace FinPulse.Api.Authorization;

// Lives in Api because only the web layer knows about HttpContext; Application sees the interface.
internal sealed class CurrentUser(IHttpContextAccessor httpContextAccessor) : ICurrentUser
{
    public Guid UserId => Guid.Parse(GetClaim(FinPulseClaimTypes.UserId));
    public Guid CompanyId => Guid.Parse(GetClaim(FinPulseClaimTypes.CompanyId));
    public UserRole Role => Enum.Parse<UserRole>(GetClaim(FinPulseClaimTypes.Role));

    // Every token we issue has these claims; a missing one means the endpoint was not protected, which is a bug.
    private string GetClaim(string type) =>
        httpContextAccessor.HttpContext?.User.FindFirstValue(type)
        ?? throw new InvalidOperationException($"Claim '{type}' is missing; is the endpoint protected?");
}
