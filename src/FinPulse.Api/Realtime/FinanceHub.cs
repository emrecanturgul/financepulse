using System.Security.Claims;
using FinPulse.Application.Abstractions.Authentication;
using Microsoft.AspNetCore.SignalR;

namespace FinPulse.Api.Realtime;

// Listen-only: the server pushes, the browser never invokes anything, so this class has no client-callable methods.
// Authentication comes from the fallback policy (and MapHub), not from an attribute that could be forgotten.
public sealed class FinanceHub : Hub
{
    public override async Task OnConnectedAsync()
    {
        // The group comes from the validated token only; nothing the client sends can choose it.
        if (!Guid.TryParse(Context.User?.FindFirstValue(FinPulseClaimTypes.CompanyId), out var companyId))
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, RealtimeGroups.Company(companyId));
        await base.OnConnectedAsync();
    }
}

internal static class RealtimeGroups
{
    public static string Company(Guid companyId) => $"company:{companyId:D}";
}
