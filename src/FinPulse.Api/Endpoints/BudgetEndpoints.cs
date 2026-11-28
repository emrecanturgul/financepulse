using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Budgets.DeleteBudget;
using FinPulse.Application.Features.Budgets.GetBudgets;
using FinPulse.Application.Features.Budgets.GetBudgetUsage;
using FinPulse.Application.Features.Budgets.UpsertBudget;

namespace FinPulse.Api.Endpoints;

internal static class BudgetEndpoints
{
    public static IEndpointRouteBuilder MapBudgetEndpoints(this IEndpointRouteBuilder app)
    {
        // Reading is for every signed-in user of the company (fallback policy); changing is for managers.
        var group = app.MapGroup("/api/budgets").WithTags("Budgets");

        group.MapGet("/", async ([AsParameters] GetBudgetsQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        group.MapGet("/usage", async ([AsParameters] GetBudgetUsageQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        group.MapPut("/", async (UpsertBudgetCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(command, cancellationToken)))
            .RequireAuthorization(Policies.Manager);

        group.MapDelete("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new DeleteBudgetCommand(id), cancellationToken);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.Manager);

        return app;
    }
}
