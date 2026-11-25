using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Users.CreateUser;

namespace FinPulse.Api.Endpoints;

internal static class UserEndpoints
{
    public static IEndpointRouteBuilder MapUserEndpoints(this IEndpointRouteBuilder app)
    {
        // Only managers manage people; a viewer gets 403 before the handler runs.
        var group = app.MapGroup("/api/users").WithTags("Users").RequireAuthorization(Policies.Manager);

        group.MapPost("/", async (CreateUserCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var created = await dispatcher.Send(command, cancellationToken);
            return TypedResults.Created($"/api/users/{created.Id}", created);
        });

        return app;
    }
}
