using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Counterparties.CreateCounterparty;
using FinPulse.Application.Features.Counterparties.DeleteCounterparty;
using FinPulse.Application.Features.Counterparties.GetCounterparties;

namespace FinPulse.Api.Endpoints;

internal static class CounterpartyEndpoints
{
    public static IEndpointRouteBuilder MapCounterpartyEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/counterparties").WithTags("Counterparties");

        group.MapGet("/", async ([AsParameters] GetCounterpartiesQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        group.MapPost("/", async (CreateCounterpartyCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var created = await dispatcher.Send(command, cancellationToken);
            return TypedResults.Created($"/api/counterparties/{created.Id}", created);
        }).RequireAuthorization(Policies.Manager);

        group.MapDelete("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new DeleteCounterpartyCommand(id), cancellationToken);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.Manager);

        return app;
    }
}
