using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Irma.Api.Tests.Integration;

/// <summary>
/// Guards against a new endpoint being exposed without authorization (constitution: security by default).
/// </summary>
public sealed class EndpointAuthorizationCoverageTests(ApiFixture api) : ApiTestBase(api)
{
    private static readonly string[] AnonymousAllowList = ["/health", "/alive"];

    private IReadOnlyList<RouteEndpoint> Endpoints() =>
        Api.Services.GetRequiredService<EndpointDataSource>().Endpoints.OfType<RouteEndpoint>().ToList();

    [Fact]
    public void Every_api_endpoint_requires_authorization_and_none_allow_anonymous()
    {
        var apiEndpoints = Endpoints().Where(e => e.RoutePattern.RawText!.StartsWith("/api", StringComparison.Ordinal)).ToList();

        Assert.NotEmpty(apiEndpoints);
        foreach (var endpoint in apiEndpoints)
        {
            Assert.True(
                endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0,
                $"{endpoint.RoutePattern.RawText} has no authorization requirement.");
            Assert.Null(endpoint.Metadata.GetMetadata<IAllowAnonymous>());
        }
    }

    [Fact]
    public void Only_health_endpoints_are_anonymous()
    {
        var anonymous = Endpoints()
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is not null)
            .Select(e => e.RoutePattern.RawText!)
            .ToList();

        Assert.All(anonymous, route => Assert.Contains(route, AnonymousAllowList));
    }

    [Fact]
    public async Task Every_api_endpoint_rejects_unauthenticated_requests()
    {
        using var client = Api.CreateClient();

        foreach (var endpoint in Endpoints().Where(e => e.RoutePattern.RawText!.StartsWith("/api", StringComparison.Ordinal)))
        {
            var path = System.Text.RegularExpressions.Regex.Replace(endpoint.RoutePattern.RawText!, "\\{[^}]+\\}", Guid.NewGuid().ToString());
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? ["GET"];

            foreach (var method in methods)
            {
                using var request = new HttpRequestMessage(new HttpMethod(method), path);
                using var response = await client.SendAsync(request);
                Assert.True(
                    response.StatusCode == HttpStatusCode.Unauthorized,
                    $"{method} {endpoint.RoutePattern.RawText} returned {(int)response.StatusCode} when unauthenticated.");
            }
        }
    }
}
