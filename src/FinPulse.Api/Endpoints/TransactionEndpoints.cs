using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Transactions.CreateTransaction;
using FinPulse.Application.Features.Transactions.DeleteTransaction;
using FinPulse.Application.Features.Transactions.GetTransaction;
using FinPulse.Application.Features.Transactions.GetTransactions;

namespace FinPulse.Api.Endpoints;

internal static class TransactionEndpoints
{
    public static IEndpointRouteBuilder MapTransactionEndpoints(this IEndpointRouteBuilder app)
    {
        // Reading is for every signed-in user of the company (fallback policy); changing is for managers.
        var group = app.MapGroup("/api/transactions").WithTags("Transactions");

        // [AsParameters]: ?from=&to=&categoryId=&type=&currency=&search=&sort=&page=&pageSize= bind straight to the query record.
        group.MapGet("/", async ([AsParameters] GetTransactionsQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        group.MapGet("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetTransactionQuery(id), cancellationToken)));

        group.MapPost("/", async (CreateTransactionCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var created = await dispatcher.Send(command, cancellationToken);
            return TypedResults.Created($"/api/transactions/{created.Id}", created);
        }).RequireAuthorization(Policies.Manager);

        group.MapDelete("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new DeleteTransactionCommand(id), cancellationToken);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.Manager);

        return app;
    }
}
