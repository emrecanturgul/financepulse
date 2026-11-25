using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Companies.GetMyCompany;
using FinPulse.Application.Features.Companies.UpdateMyCompany;

namespace FinPulse.Api.Endpoints;

// Only "/me": listing or addressing companies by id would let one tenant reach another.
// Companies are created by registration and are not deletable through the API (it would wipe all financial data).
internal static class CompanyEndpoints
{
    public static IEndpointRouteBuilder MapCompanyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/companies").WithTags("Companies");

        group.MapGet("/me", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetMyCompanyQuery(), cancellationToken)));

        group.MapPut("/me", async (UpdateMyCompanyCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(command, cancellationToken)))
            .RequireAuthorization(Policies.Manager);

        return app;
    }
}
