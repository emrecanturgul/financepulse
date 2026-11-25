using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Authentication;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Auth;
using FinPulse.Application.Features.Auth.GetCurrentUser;
using FinPulse.Application.Features.Auth.Login;
using FinPulse.Application.Features.Auth.Logout;
using FinPulse.Application.Features.Auth.RefreshSession;
using FinPulse.Application.Features.Auth.Register;

namespace FinPulse.Api.Endpoints;

// What the client sees: the access token only. The refresh token goes into an HttpOnly cookie.
internal sealed record AuthResponse(string AccessToken, DateTimeOffset ExpiresAt);

// Endpoints only translate HTTP to requests and back; all rules live in the handlers.
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        // Every endpoint requires a signed-in user by default (fallback policy); the sign-in endpoints opt out one by one.
        // Not on the group: AllowAnonymous always wins over RequireAuthorization, so it would also open /me.
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterCommand command, HttpResponse response, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            // 201 + Location of the new user's profile; the body already holds a token, so no second login is needed.
            TypedResults.Created("/api/auth/me", StartSession(response, await dispatcher.Send(command, cancellationToken))))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth);

        group.MapPost("/login", async (LoginCommand command, HttpResponse response, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(StartSession(response, await dispatcher.Send(command, cancellationToken))))
            .AllowAnonymous()
            .RequireRateLimiting(RateLimitPolicies.Auth);

        group.MapPost("/refresh", async (HttpContext context, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var command = new RefreshSessionCommand(RefreshTokenCookie.Read(context.Request) ?? "");
            return TypedResults.Ok(StartSession(context.Response, await dispatcher.Send(command, cancellationToken)));
        })
        // The access token may already be expired here; the refresh cookie is the credential.
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicies.Auth);

        group.MapPost("/logout", async (HttpContext context, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new LogoutCommand(RefreshTokenCookie.Read(context.Request) ?? ""), cancellationToken);
            RefreshTokenCookie.Delete(context.Response);
            // Same answer whether or not a session existed, so the endpoint reveals nothing about tokens.
            return TypedResults.NoContent();
        })
        .AllowAnonymous()
        .RequireRateLimiting(RateLimitPolicies.Auth);

        // Protected by the fallback policy.
        group.MapGet("/me", async (ICurrentUser currentUser, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetCurrentUserQuery(currentUser.UserId), cancellationToken)));

        return app;
    }

    private static AuthResponse StartSession(HttpResponse response, AuthResult result)
    {
        RefreshTokenCookie.Write(response, result.RefreshToken, result.RefreshTokenExpiresAt);
        return new AuthResponse(result.AccessToken, result.AccessTokenExpiresAt);
    }
}
