using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Irma.Api.Domain;
using Irma.Api.Features;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Irma.Api.Tests.Integration;

/// <summary>People who only have coordinates (no address) keep working until an administrator adds an address.</summary>
public sealed class LegacyLocationTests(ApiFixture api) : ApiTestBase(api)
{
    private HttpClient Admin => Api.CreateClient(TestUser.Admin());

    private async Task<Guid> SeedLegacyAsync(string name, string email, double latitude = 40.0, double longitude = -75.0)
    {
        var id = Guid.NewGuid();
        await Api.WithDbAsync(async db =>
        {
            db.People.Add(new Person
            {
                Id = id,
                DisplayName = name,
                Email = email,
                Location = new Point(longitude, latitude) { SRID = 4326 },
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        });
        return id;
    }

    private Task<Person> LoadAsync(Guid id) => Api.WithDbAsync(db => db.People.AsNoTracking().SingleAsync(p => p.Id == id));

    [Fact]
    public async Task A_person_with_coordinates_and_no_address_is_returned_with_a_null_address()
    {
        var id = await SeedLegacyAsync("Legacy", "legacy@example.test");

        var body = await (await Admin.GetAsync($"/api/v1/personnel/{id}")).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal(JsonValueKind.Null, body.GetProperty("address").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("locationResolvedAt").ValueKind);
        Assert.Equal(40.0, body.GetProperty("location").GetProperty("latitude").GetDouble(), 6);
        Assert.Equal(-75.0, body.GetProperty("location").GetProperty("longitude").GetDouble(), 6);
    }

    [Fact]
    public async Task Editing_other_details_keeps_the_coordinates_and_does_not_geocode()
    {
        var id = await SeedLegacyAsync("Legacy", "legacy@example.test");
        Api.Geocoder.Reset();

        var omitted = await Admin.PutAsJsonAsync($"/api/v1/personnel/{id}", new { displayName = "Legacy Renamed", email = "legacy@example.test" });
        var nullAddress = await Admin.PutAsJsonAsync($"/api/v1/personnel/{id}", new { displayName = "Legacy Again", email = "legacy@example.test", address = (string?)null });

        Assert.Equal(HttpStatusCode.OK, omitted.StatusCode);
        Assert.Equal(HttpStatusCode.OK, nullAddress.StatusCode);
        var stored = await LoadAsync(id);
        Assert.Equal("Legacy Again", stored.DisplayName);
        Assert.Equal(new GeoPoint(40.0, -75.0), stored.Location.ToGeoPoint());
        Assert.Null(stored.Address);
        Assert.Null(stored.LocationResolvedAt);
        Assert.Empty(Api.Geocoder.Calls);
    }

    [Fact]
    public async Task A_legacy_person_is_still_linked_to_a_nearby_event()
    {
        await SeedLegacyAsync("Legacy", "legacy@example.test", 40.01, -75.0);

        var detail = await Admin.CreateEventAsync(radiusMiles: 5m);

        Assert.Equal(["Legacy"], detail.LinkedNames());
        Assert.Empty(detail.UnknownNames());
    }

    [Fact]
    public async Task Adding_an_address_replaces_the_coordinates_and_records_when()
    {
        var id = await SeedLegacyAsync("Legacy", "legacy@example.test");

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{id}", new
        {
            displayName = "Legacy",
            email = "legacy@example.test",
            address = TestAddress.At(41.5, -76.5),
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var stored = await LoadAsync(id);
        Assert.Equal("Resolved: geo:41.5,-76.5", stored.Address);
        Assert.Equal(new GeoPoint(41.5, -76.5), stored.Location.ToGeoPoint());
        Assert.NotNull(stored.LocationResolvedAt);
    }

    [Fact]
    public async Task A_failed_lookup_leaves_the_legacy_coordinates_in_place()
    {
        var id = await SeedLegacyAsync("Legacy", "legacy@example.test");

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{id}", new
        {
            displayName = "Legacy",
            email = "legacy@example.test",
            address = "99999 Nowhere Lane",
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal(new GeoPoint(40.0, -75.0), (await LoadAsync(id)).Location.ToGeoPoint());
    }

    [Fact]
    public async Task A_blank_address_clears_the_legacy_coordinates()
    {
        var id = await SeedLegacyAsync("Legacy", "legacy@example.test");

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{id}", new
        {
            displayName = "Legacy",
            email = "legacy@example.test",
            address = "",
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await LoadAsync(id)).Location);
    }
}
