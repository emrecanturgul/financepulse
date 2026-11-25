using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.ExchangeRates.GetCurrentExchangeRates;
using FinPulse.Application.Features.ExchangeRates.GetExchangeRates;
using FinPulse.Application.Features.ExchangeRates.GetRateOnOrBefore;
using FinPulse.Application.Features.ExchangeRates.ImportExchangeRates;

namespace FinPulse.Api.Endpoints;

internal static class ExchangeRateEndpoints
{
    public static IEndpointRouteBuilder MapExchangeRateEndpoints(this IEndpointRouteBuilder app)
    {
        // Rates are shared reference data: any signed-in user reads them (fallback policy).
        var group = app.MapGroup("/api/exchange-rates").WithTags("ExchangeRates");

        // Latest USD and EUR rate for the dashboard cards (served from Redis when available).
        group.MapGet("/current", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetCurrentExchangeRatesQuery(), cancellationToken)));

        group.MapGet("/", async ([AsParameters] GetExchangeRatesQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(query, cancellationToken)));

        // Gap rule: a weekend or holiday date answers with the last published rate before it.
        group.MapGet("/on-or-before", async ([AsParameters] GetRateOnOrBeforeQuery query, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            await dispatcher.Send(query, cancellationToken) is { } rate
                ? Results.Ok(rate)
                : Results.NotFound());

        // Rates belong to every company, yet anyone who signs up becomes a Manager of their own company, so a Manager-only
        // import would let any stranger spend the shared EVDS quota. Until a system job does this (tasks 47, 55),
        // the import exists only in development.
        if (app.ServiceProvider.GetRequiredService<IHostEnvironment>().IsDevelopment())
        {
            // Runs several EVDS calls, so it is a POST (not safe to repeat blindly), though re-running is harmless.
            group.MapPost("/import", async (ImportExchangeRatesCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
                TypedResults.Ok(await dispatcher.Send(command, cancellationToken)))
                .RequireAuthorization(Policies.Manager);
        }

        return app;
    }
}
