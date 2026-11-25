using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.ExchangeRates.GetExchangeRates;
using FinPulse.Application.Features.ExchangeRates.GetRateOnOrBefore;
using FinPulse.Application.Features.ExchangeRates.ImportExchangeRates;

namespace FinPulse.Api.Endpoints;

internal static class ExchangeRateEndpoints
{
    public static IEndpointRouteBuilder MapExchangeRateEndpoints(this IEndpointRouteBuilder app)
    {
        // Rates are shared reference data: any signed-in user reads them (fallback policy), only managers import.
        var group = app.MapGroup("/api/exchange-rates").WithTags("ExchangeRates");

        group.MapGet("/", async ([AsParameters] GetExchangeRatesQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        // Gap rule: a weekend or holiday date answers with the last published rate before it.
        group.MapGet("/on-or-before", async ([AsParameters] GetRateOnOrBeforeQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            await dispatcher.Send(query, cancellationToken) is { } rate
                ? Results.Ok(rate)
                : Results.NotFound());

        // Runs several EVDS calls, so it is a POST (not safe to repeat blindly), though re-running is harmless.
        group.MapPost("/import", async (ImportExchangeRatesCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(command, cancellationToken)))
            .RequireAuthorization(Policies.Manager);

        return app;
    }
}
