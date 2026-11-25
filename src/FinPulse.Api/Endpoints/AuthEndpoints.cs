using System.Security.Claims;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Auth.GetCurrentUser;
using FinPulse.Application.Features.Auth.Login;
using FinPulse.Application.Features.Auth.Register;

namespace FinPulse.Api.Endpoints;

// Endpoints only translate HTTP to requests and back; all rules live in the handlers.
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            // 201 + Location of the new user's profile; the body already holds a token, so no second login is needed.
            TypedResults.Created("/api/auth/me", await dispatcher.Send(command, cancellationToken)));

        group.MapPost("/login", async (LoginCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(command, cancellationToken)));

        group.MapGet("/me", async (ClaimsPrincipal principal, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            // The authorization requirement guarantees a validated token, and every token we issue carries "sub".
            var userId = Guid.Parse(principal.FindFirstValue(FinPulseClaimTypes.UserId)!);
            return TypedResults.Ok(await dispatcher.Send(new GetCurrentUserQuery(userId), cancellationToken));
        })
        .RequireAuthorization();

        return app;
    }
}
