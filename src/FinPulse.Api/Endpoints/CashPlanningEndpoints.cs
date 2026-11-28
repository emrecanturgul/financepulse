using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.CashPlanning.CreatePlannedCashFlow;
using FinPulse.Application.Features.CashPlanning.DeletePlannedCashFlow;
using FinPulse.Application.Features.CashPlanning.GetCashPosition;
using FinPulse.Application.Features.CashPlanning.GetPlannedCashFlows;
using FinPulse.Application.Features.CashPlanning.GetUpcomingCashFlows;
using FinPulse.Application.Features.CashPlanning.UpdateCashPosition;

namespace FinPulse.Api.Endpoints;

// Inputs of the cash calendar (tasks 39a, 39b): where the balance starts and which flows are already known.
internal static class CashPlanningEndpoints
{
    public static IEndpointRouteBuilder MapCashPlanningEndpoints(this IEndpointRouteBuilder app)
    {
        var position = app.MapGroup("/api/companies/me/cash-position").WithTags("CashPlanning");

        position.MapGet("/", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetCashPositionQuery(), cancellationToken)));

        position.MapPut("/", async (UpdateCashPositionCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(command, cancellationToken)))
            .RequireAuthorization(Policies.Manager);

        var plans = app.MapGroup("/api/planned-cash-flows").WithTags("CashPlanning");

        plans.MapGet("/", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetPlannedCashFlowsQuery(), cancellationToken)));

        plans.MapGet("/upcoming", async ([AsParameters] GetUpcomingCashFlowsQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        plans.MapPost("/", async (CreatePlannedCashFlowCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var created = await dispatcher.Send(command, cancellationToken);
            return TypedResults.Created($"/api/planned-cash-flows/{created.Id}", created);
        }).RequireAuthorization(Policies.Manager);

        plans.MapDelete("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new DeletePlannedCashFlowCommand(id), cancellationToken);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.Manager);

        return app;
    }
}
