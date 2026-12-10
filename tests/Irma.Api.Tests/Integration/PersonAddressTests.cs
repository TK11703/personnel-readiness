using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Irma.Api.Features;
using Irma.Api.Features.Geocoding;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Tests.Integration;

public sealed class PersonAddressTests(ApiFixture api) : ApiTestBase(api)
{
    private HttpClient Admin => Api.CreateClient(TestUser.Admin());

    private Task<Domain.Person> LoadAsync(Guid id) =>
        Api.WithDbAsync(db => db.People.AsNoTracking().SingleAsync(p => p.Id == id));

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    [Fact]
    public async Task Create_with_an_address_stores_the_standardized_address_location_and_resolved_time()
    {
        var created = await Admin.CreatePersonAsync("Ada", "ada@example.test", address: TestAddress.At(40.5, -75.25));

        Assert.Equal("Resolved: geo:40.5,-75.25", created.GetProperty("address").GetString());
        Assert.Equal(40.5, created.GetProperty("location").GetProperty("latitude").GetDouble(), 6);
        Assert.Equal(-75.25, created.GetProperty("location").GetProperty("longitude").GetDouble(), 6);
        Assert.NotEqual(JsonValueKind.Null, created.GetProperty("locationResolvedAt").ValueKind);

        var stored = await LoadAsync(created.GetId());
        Assert.Equal("Resolved: geo:40.5,-75.25", stored.Address);
        Assert.Equal(new GeoPoint(40.5, -75.25), stored.Location.ToGeoPoint());
        Assert.NotNull(stored.LocationResolvedAt);
    }

    [Fact]
    public async Task Update_with_a_different_address_replaces_address_location_and_resolved_time()
    {
        var person = await Admin.CreatePersonAsync("Grace", "grace@example.test", address: TestAddress.At(40, -75));
        var before = await LoadAsync(person.GetId());

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Grace",
            email = "grace@example.test",
            address = TestAddress.At(41, -76),
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var after = await LoadAsync(person.GetId());
        Assert.Equal("Resolved: geo:41,-76", after.Address);
        Assert.Equal(new GeoPoint(41, -76), after.Location.ToGeoPoint());
        Assert.True(after.LocationResolvedAt > before.LocationResolvedAt);
    }

    [Fact]
    public async Task Update_that_omits_or_repeats_the_address_does_not_geocode_and_keeps_the_location()
    {
        var person = await Admin.CreatePersonAsync("Katherine", "kj@example.test", address: TestAddress.At(40, -75));
        var before = await LoadAsync(person.GetId());
        Api.Geocoder.Reset();

        var nameOnly = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Katherine J.",
            email = "kj@example.test",
        });
        var sameAddressOtherCase = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Katherine J.",
            email = "kj@example.test",
            address = "  RESOLVED:   GEO:40,-75 ",
        });

        Assert.Equal(HttpStatusCode.OK, nameOnly.StatusCode);
        Assert.Equal(HttpStatusCode.OK, sameAddressOtherCase.StatusCode);
        Assert.Empty(Api.Geocoder.Calls);
        var after = await LoadAsync(person.GetId());
        Assert.Equal("Katherine J.", after.DisplayName);
        Assert.Equal(before.Address, after.Address);
        Assert.Equal(before.Location.ToGeoPoint(), after.Location.ToGeoPoint());
        Assert.Equal(before.LocationResolvedAt, after.LocationResolvedAt);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_blank_address_on_update_clears_address_location_and_resolved_time(string blank)
    {
        var person = await Admin.CreatePersonAsync("Dorothy", "dv@example.test", address: TestAddress.At(40, -75));

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Dorothy",
            email = "dv@example.test",
            address = blank,
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await ReadAsync(response);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("address").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("location").ValueKind);
        Assert.Equal(JsonValueKind.Null, body.GetProperty("locationResolvedAt").ValueKind);
        var stored = await LoadAsync(person.GetId());
        Assert.Null(stored.Address);
        Assert.Null(stored.Location);
        Assert.Null(stored.LocationResolvedAt);
    }

    [Fact]
    public async Task A_blank_address_on_create_creates_a_person_with_no_location()
    {
        var created = await Admin.CreatePersonAsync("Mary", "mj@example.test", address: "   ");

        Assert.Equal(JsonValueKind.Null, created.GetProperty("address").ValueKind);
        Assert.Equal(JsonValueKind.Null, created.GetProperty("location").ValueKind);
        Assert.Empty(Api.Geocoder.Calls);
    }

    [Fact]
    public async Task Coordinates_sent_by_a_client_are_ignored()
    {
        var created = await Admin.PostAsJsonAsync("/api/v1/personnel", new
        {
            displayName = "Forged",
            email = "forged@example.test",
            address = TestAddress.At(40, -75),
            location = new { latitude = 1.0, longitude = 2.0 },
        });
        var person = await ReadAsync(created);
        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        Assert.Equal(40, person.GetProperty("location").GetProperty("latitude").GetDouble(), 6);

        var noAddress = await Admin.PostAsJsonAsync("/api/v1/personnel", new
        {
            displayName = "Forged Two",
            email = "forged2@example.test",
            location = new { latitude = 1.0, longitude = 2.0 },
        });
        Assert.Equal(JsonValueKind.Null, (await ReadAsync(noAddress)).GetProperty("location").ValueKind);

        var update = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Forged",
            email = "forged@example.test",
            location = new { latitude = 1.0, longitude = 2.0 },
        });
        Assert.Equal(HttpStatusCode.OK, update.StatusCode);
        Assert.Equal(new GeoPoint(40, -75), (await LoadAsync(person.GetId())).Location.ToGeoPoint());
    }

    [Fact]
    public async Task Addresses_are_limited_to_500_characters()
    {
        var atLimit = TestAddress.At(40, -75).PadRight(500, 'x');

        var ok = await Admin.PostAsJsonAsync("/api/v1/personnel", new { displayName = "Long", email = "long@example.test", address = atLimit });
        var tooLong = await Admin.PostAsJsonAsync("/api/v1/personnel", new { displayName = "Longer", email = "longer@example.test", address = atLimit + "x" });

        Assert.Equal(HttpStatusCode.Created, ok.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.True((await ReadAsync(tooLong)).GetProperty("errors").TryGetProperty("Address", out _));
    }

    [Fact]
    public async Task Lookup_returns_the_matches_and_saves_nothing()
    {
        var response = await Admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = TestAddress.At(40, -75) });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var matches = (await ReadAsync(response)).GetProperty("matches").EnumerateArray().ToList();
        var match = Assert.Single(matches);
        Assert.Equal("Resolved: geo:40,-75", match.GetProperty("formattedAddress").GetString());
        Assert.Equal(40, match.GetProperty("location").GetProperty("latitude").GetDouble(), 6);
        Assert.Equal("High", match.GetProperty("confidence").GetString());
        Assert.Empty(await Api.WithDbAsync(db => db.People.ToListAsync()));
    }

    [Fact]
    public async Task Lookup_returns_every_candidate_for_an_ambiguous_address()
    {
        Api.Geocoder.Enqueue(new GeocodeOutcome.Ambiguous([
            new AddressMatch("128 N Main St", new GeoPoint(40, -75), "Medium"),
            new AddressMatch("128 S Main St", new GeoPoint(40.01, -75), "Medium"),
        ]));

        var response = await Admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = "128 Main St" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(2, (await ReadAsync(response)).GetProperty("matches").GetArrayLength());
    }

    [Fact]
    public async Task Lookup_validates_the_request()
    {
        var empty = await Admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = "" });
        var tooLong = await Admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = new string('a', 501) });

        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Empty(Api.Geocoder.Calls);
    }

    [Fact]
    public async Task Only_administrators_can_use_addresses()
    {
        var person = await Admin.CreatePersonAsync("Target", "target@example.test");
        var user = Api.CreateClient(TestUser.User());
        Api.Geocoder.Reset();

        var lookup = await user.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = TestAddress.At(40, -75) });
        var create = await user.PostAsJsonAsync("/api/v1/personnel", new { displayName = "X", email = "x@example.test", address = TestAddress.At(40, -75) });
        var update = await user.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new { displayName = "Target", email = "target@example.test", address = TestAddress.At(40, -75) });

        Assert.Equal(HttpStatusCode.Forbidden, lookup.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
        Assert.Empty(Api.Geocoder.Calls);
    }

    [Fact]
    public async Task Get_and_list_include_the_address_fields()
    {
        var person = await Admin.CreatePersonAsync("Listed", "listed@example.test", address: TestAddress.At(40, -75));

        var get = await ReadAsync(await Admin.GetAsync($"/api/v1/personnel/{person.GetId()}"));
        var list = await ReadAsync(await Admin.GetAsync("/api/v1/personnel"));

        Assert.Equal("Resolved: geo:40,-75", get.GetProperty("address").GetString());
        Assert.Equal("Resolved: geo:40,-75", list.GetProperty("items")[0].GetProperty("address").GetString());
    }
}
