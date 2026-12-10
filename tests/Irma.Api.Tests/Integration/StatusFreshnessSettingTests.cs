using System.Net;

namespace Irma.Api.Tests.Integration;

public sealed class StatusFreshnessSettingTests(ApiFixture api) : ApiTestBase(api)
{
    private static IReadOnlyDictionary<string, string?> Setting(string value) =>
        new Dictionary<string, string?> { ["StatusFreshness:StaleAfterMonths"] = value };

    [Theory]
    [InlineData("0")]
    [InlineData("121")]
    [InlineData("abc")]
    public async Task An_invalid_threshold_stops_the_API_at_startup(string value)
    {
        await Assert.ThrowsAnyAsync<Exception>(async () =>
        {
            var client = Api.CreateClient(TestUser.User(), Setting(value));
            await client.GetAsync("/api/v1/dashboard");
        });
    }

    [Fact]
    public async Task A_valid_threshold_starts_normally()
    {
        var client = Api.CreateClient(TestUser.User(), Setting("2"));

        var response = await client.GetAsync("/api/v1/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task An_omitted_threshold_uses_the_default_and_starts_normally()
    {
        var response = await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/dashboard");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}
