using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.FxPositions.CreateFxPosition;
using FinPulse.Application.Features.FxPositions.DeleteFxPosition;
using FinPulse.Application.Features.FxPositions.GetFxPositionSummary;
using FinPulse.Application.Features.FxPositions.ListFxPositions;

namespace FinPulse.Api.Endpoints;

internal static class FxPositionEndpoints
{
    public static IEndpointRouteBuilder MapFxPositionEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/fx-positions").WithTags("FxPositions");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new ListFxPositionsQuery(), cancellationToken)));

        group.MapGet("/summary", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetFxPositionSummaryQuery(), cancellationToken)));

        group.MapPost("/", async (CreateFxPositionCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var position = await dispatcher.Send(command, cancellationToken);
            return TypedResults.Created($"/api/fx-positions/{position.Id}", position);
        }).RequireAuthorization(Policies.Manager);

        group.MapDelete("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new DeleteFxPositionCommand(id), cancellationToken);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.Manager);

        return app;
    }
}
