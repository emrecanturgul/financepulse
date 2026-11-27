using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Reports.GetCategoryBreakdown;
using FinPulse.Application.Features.Reports.GetPeriodSummary;

namespace FinPulse.Api.Endpoints;

internal static class ReportEndpoints
{
    public static IEndpointRouteBuilder MapReportEndpoints(this IEndpointRouteBuilder app)
    {
        // Read-only, so any signed-in user of the company may call these (fallback policy).
        var group = app.MapGroup("/api/reports").WithTags("Reports");

        group.MapGet("/summary", async ([AsParameters] GetPeriodSummaryQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        group.MapGet("/categories", async ([AsParameters] GetCategoryBreakdownQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        return app;
    }
}
