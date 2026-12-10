using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Irma.Api.Tests.Integration;

public sealed class AuthorizationTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Request_without_a_token_returns_401()
    {
        var response = await Api.CreateClient().GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Token_without_a_known_role_returns_403()
    {
        var response = await Api.CreateClient(TestUser.NoRole()).GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Fact]
    public async Task User_token_returns_200()
    {
        var response = await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("User", body.GetProperty("roles")[0].GetString());
    }

    [Fact]
    public async Task Administrator_token_returns_200()
    {
        var response = await Api.CreateClient(TestUser.Admin()).GetAsync("/api/v1/me");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Administrator", body.GetProperty("roles")[0].GetString());
    }
}
