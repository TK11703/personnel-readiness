using System.Net;

namespace Irma.Api.Tests.Integration;

public sealed class SecurityHeadersTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Api_responses_are_not_cacheable_and_not_sniffable()
    {
        using var client = Api.CreateClient(TestUser.User());

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
    }

    [Fact]
    public async Task Rejected_requests_also_carry_the_headers()
    {
        using var client = Api.CreateClient();

        using var response = await client.GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Contains("nosniff", response.Headers.GetValues("X-Content-Type-Options"));
    }

    [Fact]
    public async Task Oversized_request_bodies_are_rejected()
    {
        using var client = Api.CreateClient(TestUser.Admin());
        var huge = new string('a', 2 * 1024 * 1024);

        using var response = await client.PostAsync(
            "/api/v1/personnel",
            new StringContent($"{{\"displayName\":\"{huge}\"}}", System.Text.Encoding.UTF8, "application/json"));

        Assert.True(
            response.StatusCode is HttpStatusCode.RequestEntityTooLarge or HttpStatusCode.BadRequest,
            $"Unexpected status {(int)response.StatusCode}.");
    }
}
