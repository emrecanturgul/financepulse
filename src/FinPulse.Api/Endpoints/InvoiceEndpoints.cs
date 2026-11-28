using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Invoices.CreateInvoice;
using FinPulse.Application.Features.Invoices.DeleteInvoice;
using FinPulse.Application.Features.Invoices.GetInvoices;
using FinPulse.Application.Features.Invoices.PayInvoice;

namespace FinPulse.Api.Endpoints;

// Body of POST pay: only the date; the id comes from the route so the two can never disagree.
internal sealed record PayInvoiceRequest(DateOnly PaidDate);

internal static class InvoiceEndpoints
{
    public static IEndpointRouteBuilder MapInvoiceEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/invoices").WithTags("Invoices");

        group.MapGet("/", async ([AsParameters] GetInvoicesQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        group.MapPost("/", async (CreateInvoiceCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var created = await dispatcher.Send(command, cancellationToken);
            return TypedResults.Created($"/api/invoices/{created.Id}", created);
        }).RequireAuthorization(Policies.Manager);

        group.MapPost("/{id:guid}/pay", async (Guid id, PayInvoiceRequest body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new PayInvoiceCommand(id, body.PaidDate), cancellationToken)))
            .RequireAuthorization(Policies.Manager);

        group.MapDelete("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new DeleteInvoiceCommand(id), cancellationToken);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.Manager);

        return app;
    }
}
