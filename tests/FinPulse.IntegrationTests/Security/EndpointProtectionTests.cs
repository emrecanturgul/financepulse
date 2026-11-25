using System.Net;
using FinPulse.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace FinPulse.IntegrationTests.Security;

public sealed class EndpointProtectionTests(ApiFactory factory)
{
    // Changing this list is a security decision; the test makes it visible in review.
    private static readonly string[] AnonymousEndpoints =
    [
        "POST /api/auth/login",
        "POST /api/auth/logout",
        "POST /api/auth/refresh",
        "POST /api/auth/register",
    ];

    [Fact]
    public void Only_the_sign_in_endpoints_allow_anonymous_access()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>();

        var anonymous = endpoints
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => $"{string.Join(",", e.Metadata.GetMetadata<Microsoft.AspNetCore.Routing.HttpMethodMetadata>()?.HttpMethods ?? [])} /{e.RoutePattern.RawText?.TrimStart('/')}")
            .Order()
            .ToArray();

        Assert.Equal(AnonymousEndpoints, anonymous);
    }

    [Fact]
    public async Task OpenApi_document_is_not_published_outside_development()
    {
        using var response = await factory.CreateApiClient().GetAsync("/openapi/v1.json");

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
    }
}
