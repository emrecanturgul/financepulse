using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Inflation.ImportCpi;

namespace FinPulse.Api.Endpoints;

internal static class CpiEndpoints
{
    public static IEndpointRouteBuilder MapCpiEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/cpi").WithTags("Inflation");

        // Same reasoning as the exchange rate import: shared data and a shared EVDS quota, so development only
        // until a system job owns it (the background service already refreshes CPI daily).
        if (app.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            group.MapPost("/import", async (ImportCpiCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                TypedResults.Ok(await dispatcher.Send(command, cancellationToken)))
                .RequireAuthorization(Policies.Manager);
        }

        return app;
    }
}
