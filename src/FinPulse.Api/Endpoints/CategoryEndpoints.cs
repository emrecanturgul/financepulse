using FinPulse.Api.Authorization;
using FinPulse.Application.Abstractions.Messaging;
using FinPulse.Application.Features.Categories.CreateCategory;
using FinPulse.Application.Features.Categories.DeleteCategory;
using FinPulse.Application.Features.Categories.GetCategories;
using FinPulse.Application.Features.Categories.RenameCategory;

namespace FinPulse.Api.Endpoints;

// Body of PUT: only the name; the id comes from the route so the two can never disagree.
internal sealed record RenameCategoryRequest(string Name);

internal static class CategoryEndpoints
{
    public static IEndpointRouteBuilder MapCategoryEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/categories").WithTags("Categories");

        group.MapGet("/", async (IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new GetCategoriesQuery(), cancellationToken)));

        group.MapPost("/", async (CreateCategoryCommand command, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            var created = await dispatcher.Send(command, cancellationToken);
            return TypedResults.Created($"/api/categories/{created.Id}", created);
        }).RequireAuthorization(Policies.Manager);

        group.MapPut("/{id:guid}", async (Guid id, RenameCategoryRequest body, IDispatcher dispatcher, CancellationToken cancellationToken) =>
            TypedResults.Ok(await dispatcher.Send(new RenameCategoryCommand(id, body.Name), cancellationToken)))
            .RequireAuthorization(Policies.Manager);

        group.MapDelete("/{id:guid}", async (Guid id, IDispatcher dispatcher, CancellationToken cancellationToken) =>
        {
            await dispatcher.Send(new DeleteCategoryCommand(id), cancellationToken);
            return TypedResults.NoContent();
        }).RequireAuthorization(Policies.Manager);

        return app;
    }
}
