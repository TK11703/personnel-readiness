using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Irma.Api.Features;
using Irma.Api.Features.Geocoding;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Tests.Integration;

public sealed class PersonAddressFailureTests(ApiFixture api) : ApiTestBase(api)
{
    private HttpClient Admin => Api.CreateClient(TestUser.Admin());

    private static GeocodeOutcome Ambiguous() => new GeocodeOutcome.Ambiguous([
        new AddressMatch("128 N Main St, Springfield, IL", new GeoPoint(39.80, -89.65), "Medium"),
        new AddressMatch("128 S Main St, Springfield, IL", new GeoPoint(39.79, -89.65), "Medium"),
    ]);

    private static async Task<JsonElement> ReadAsync(HttpResponseMessage response) =>
        await response.Content.ReadFromJsonAsync<JsonElement>();

    private Task<Domain.Person> LoadAsync(Guid id) =>
        Api.WithDbAsync(db => db.People.AsNoTracking().SingleAsync(p => p.Id == id));

    [Fact]
    public async Task Create_with_an_address_that_is_not_found_returns_422_and_creates_nothing()
    {
        var response = await Admin.PostAsJsonAsync("/api/v1/personnel", new
        {
            displayName = "Nobody",
            email = "nobody@example.test",
            address = "99999 Nowhere Lane",
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal("address_not_found", (await ReadAsync(response)).GetProperty("code").GetString());
        Assert.Empty(await Api.WithDbAsync(db => db.People.ToListAsync()));
        Assert.Empty(await Api.WithDbAsync(db => db.StatusChanges.ToListAsync()));
    }

    [Fact]
    public async Task Create_with_an_ambiguous_address_returns_422_with_candidates_and_creates_nothing()
    {
        Api.Geocoder.Enqueue(Ambiguous());

        var response = await Admin.PostAsJsonAsync("/api/v1/personnel", new
        {
            displayName = "Vague",
            email = "vague@example.test",
            address = "128 Main St",
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await ReadAsync(response);
        Assert.Equal("address_ambiguous", problem.GetProperty("code").GetString());
        var candidates = problem.GetProperty("candidates").EnumerateArray().ToList();
        Assert.Equal(2, candidates.Count);
        Assert.Equal("128 N Main St, Springfield, IL", candidates[0].GetProperty("formattedAddress").GetString());
        Assert.Equal(39.80, candidates[0].GetProperty("location").GetProperty("latitude").GetDouble(), 6);
        Assert.Equal("Medium", candidates[0].GetProperty("confidence").GetString());
        Assert.Empty(await Api.WithDbAsync(db => db.People.ToListAsync()));
    }

    [Fact]
    public async Task Create_when_the_lookup_is_unavailable_returns_503_and_creates_nothing()
    {
        Api.Geocoder.Enqueue(new GeocodeOutcome.Unavailable());

        var response = await Admin.PostAsJsonAsync("/api/v1/personnel", new
        {
            displayName = "Offline",
            email = "offline@example.test",
            address = TestAddress.At(40, -75),
        });

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.Equal("geocoding_unavailable", (await ReadAsync(response)).GetProperty("code").GetString());
        Assert.Empty(await Api.WithDbAsync(db => db.People.ToListAsync()));
    }

    public static TheoryData<string> FailureKinds => new() { "not_found", "ambiguous", "unavailable" };

    [Theory]
    [MemberData(nameof(FailureKinds))]
    public async Task A_failed_lookup_on_update_leaves_every_field_of_the_person_unchanged(string kind)
    {
        var person = await Admin.CreatePersonAsync("Original", "original@example.test", address: TestAddress.At(40, -75));
        var before = await LoadAsync(person.GetId());
        switch (kind)
        {
            case "ambiguous": Api.Geocoder.Enqueue(Ambiguous()); break;
            case "unavailable": Api.Geocoder.Enqueue(new GeocodeOutcome.Unavailable()); break;
            default: Api.Geocoder.Enqueue(new GeocodeOutcome.NotFound()); break;
        }

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Changed Name",
            email = "changed@example.test",
            address = "somewhere else entirely",
        });

        Assert.True(response.StatusCode is HttpStatusCode.UnprocessableEntity or HttpStatusCode.ServiceUnavailable);
        var after = await LoadAsync(person.GetId());
        Assert.Equal(before.DisplayName, after.DisplayName);
        Assert.Equal(before.Email, after.Email);
        Assert.Equal(before.Address, after.Address);
        Assert.Equal(before.Location.ToGeoPoint(), after.Location.ToGeoPoint());
        Assert.Equal(before.LocationResolvedAt, after.LocationResolvedAt);
        Assert.Equal(before.UpdatedAt, after.UpdatedAt);
    }

    [Fact]
    public async Task Update_with_an_ambiguous_address_returns_the_candidates()
    {
        var person = await Admin.CreatePersonAsync("Original", "original@example.test");
        Api.Geocoder.Enqueue(Ambiguous());

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Original",
            email = "original@example.test",
            address = "128 Main St",
        });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await ReadAsync(response);
        Assert.Equal("address_ambiguous", problem.GetProperty("code").GetString());
        Assert.Equal(2, problem.GetProperty("candidates").GetArrayLength());
    }

    [Fact]
    public async Task Resubmitting_a_chosen_candidates_address_saves_that_match()
    {
        var person = await Admin.CreatePersonAsync("Chooser", "chooser@example.test");
        Api.Geocoder.Enqueue(Ambiguous());
        var ambiguous = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Chooser",
            email = "chooser@example.test",
            address = "128 Main St",
        });
        var chosen = (await ReadAsync(ambiguous)).GetProperty("candidates")[1].GetProperty("formattedAddress").GetString();
        Api.Geocoder.Enqueue(new GeocodeOutcome.Success(new AddressMatch(chosen!, new GeoPoint(39.79, -89.65), "High")));

        var saved = await Admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Chooser",
            email = "chooser@example.test",
            address = chosen,
        });

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Equal("128 S Main St, Springfield, IL", (await LoadAsync(person.GetId())).Address);
    }

    [Fact]
    public async Task Lookup_reports_not_found_and_unavailable()
    {
        var notFound = await Admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = "99999 Nowhere Lane" });
        Api.Geocoder.Enqueue(new GeocodeOutcome.Unavailable());
        var unavailable = await Admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = TestAddress.At(40, -75) });

        Assert.Equal(HttpStatusCode.UnprocessableEntity, notFound.StatusCode);
        Assert.Equal("address_not_found", (await ReadAsync(notFound)).GetProperty("code").GetString());
        Assert.Equal(HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        Assert.Equal("geocoding_unavailable", (await ReadAsync(unavailable)).GetProperty("code").GetString());
    }

    [Fact]
    public async Task A_person_without_a_located_address_is_listed_as_location_unknown_on_events()
    {
        await Admin.CreatePersonAsync("Unlocated", "unlocated@example.test", address: "   ");

        var detail = await Admin.CreateEventAsync(radiusMiles: 50m);

        Assert.Equal(["Unlocated"], detail.UnknownNames());
    }
}
