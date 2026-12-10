using System.Net;
using Irma.Api.Features.Maps;

namespace Irma.Api.Tests.Integration;

public sealed class MapTileEndpointTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task A_signed_in_user_gets_the_tile_image_and_it_may_be_cached_privately()
    {
        using var response = await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/maps/tiles/12/655/1583");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("image/png", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains("private", response.Headers.CacheControl?.ToString());
        Assert.DoesNotContain("no-store", response.Headers.CacheControl?.ToString());
        Assert.Equal((MapTheme.Light, 12, 655, 1583), Api.MapTiles.LastRequest);
    }

    [Fact]
    public async Task The_dark_theme_is_passed_through()
    {
        using var response = await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/maps/tiles/3/2/4?theme=dark");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(MapTheme.Dark, Api.MapTiles.LastRequest?.Theme);
    }

    [Theory]
    [InlineData("/api/v1/maps/tiles/20/0/0")]
    [InlineData("/api/v1/maps/tiles/-1/0/0")]
    [InlineData("/api/v1/maps/tiles/3/8/0")]
    [InlineData("/api/v1/maps/tiles/3/0/-1")]
    [InlineData("/api/v1/maps/tiles/a/b/c")]
    [InlineData("/api/v1/maps/tiles/3/1/1?theme=neon")]
    public async Task Invalid_coordinates_or_themes_are_rejected_without_calling_the_service(string url)
    {
        using var response = await Api.CreateClient(TestUser.User()).GetAsync(url);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Null(Api.MapTiles.LastRequest);
    }

    [Fact]
    public async Task An_unavailable_map_service_is_reported_as_503_and_never_cached()
    {
        Api.MapTiles.Unavailable = true;

        using var response = await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/maps/tiles/3/1/1");

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Contains("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Anonymous_callers_are_rejected_and_users_without_a_role_are_forbidden()
    {
        Assert.Equal(HttpStatusCode.Unauthorized, (await Api.CreateClient().GetAsync("/api/v1/maps/tiles/3/1/1")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Api.CreateClient(TestUser.NoRole()).GetAsync("/api/v1/maps/tiles/3/1/1")).StatusCode);
    }
}
