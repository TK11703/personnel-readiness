using System.Net.Http.Json;
using Irma.Api.Tests.Integration;

namespace Irma.Api.Tests.Contract;

public sealed class PersonnelContractTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Personnel_endpoints_conform_to_the_contract()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        var person = await admin.CreatePersonAsync("Contract Person", "contract@example.test", address: TestAddress.At(40.0, -75.0));
        var id = person.GetId();

        ContractAssert.ResponseConforms("/personnel", "post", 201, person.GetRawText());

        var list = await admin.GetAsync("/api/v1/personnel");
        ContractAssert.ResponseConforms("/personnel", "get", 200, await list.Content.ReadAsStringAsync());

        var get = await admin.GetAsync($"/api/v1/personnel/{id}");
        ContractAssert.ResponseConforms("/personnel/{id}", "get", 200, await get.Content.ReadAsStringAsync());

        var put = await admin.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Red", note = "contract" });
        ContractAssert.ResponseConforms("/personnel/{id}/status", "put", 200, await put.Content.ReadAsStringAsync());

        var history = await admin.GetAsync($"/api/v1/personnel/{id}/status-history");
        ContractAssert.ResponseConforms(
            "/personnel/{id}/status-history", "get", 200, await history.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Address_lookup_and_person_update_conform_to_the_contract()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        var person = await admin.CreatePersonAsync("Address Person", "address@example.test", address: TestAddress.At(40.0, -75.0));

        var lookup = await admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = TestAddress.At(41.0, -76.0) });
        Assert.Equal(System.Net.HttpStatusCode.OK, lookup.StatusCode);
        ContractAssert.ResponseConforms("/personnel/address-lookup", "post", 200, await lookup.Content.ReadAsStringAsync());

        var put = await admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Address Person",
            email = "address@example.test",
            address = TestAddress.At(41.0, -76.0),
        });
        ContractAssert.ResponseConforms("/personnel/{id}", "put", 200, await put.Content.ReadAsStringAsync());
    }

    [Fact]
    public void Clients_cannot_send_coordinates_for_a_person()
    {
        var input = ContractAssert.Schema("PersonInput");
        var person = ContractAssert.Schema("Person");

        Assert.False(input.Properties.ContainsKey("location"));
        Assert.True(input.Properties.ContainsKey("address"));
        Assert.True(person.Properties["location"].IsReadOnly);
        Assert.True(person.Properties.ContainsKey("address"));
        Assert.True(person.Properties.ContainsKey("locationResolvedAt"));
    }

    [Fact]
    public async Task Address_problems_conform_to_the_contract()
    {
        var admin = Api.CreateClient(TestUser.Admin());

        var notFound = await admin.PostAsJsonAsync("/api/v1/personnel", new { displayName = "A", email = "a@example.test", address = "nowhere" });
        Assert.Equal(System.Net.HttpStatusCode.UnprocessableEntity, notFound.StatusCode);
        ContractAssert.ResponseConforms("/personnel", "post", 422, await notFound.Content.ReadAsStringAsync());

        Api.Geocoder.Enqueue(new Irma.Api.Features.Geocoding.GeocodeOutcome.Ambiguous([
            new("1 N Main St", new Irma.Api.Features.GeoPoint(40, -75), "Medium"),
            new("1 S Main St", new Irma.Api.Features.GeoPoint(40.1, -75), "Medium"),
        ]));
        var ambiguous = await admin.PostAsJsonAsync("/api/v1/personnel", new { displayName = "B", email = "b@example.test", address = "1 Main St" });
        ContractAssert.ResponseConforms("/personnel", "post", 422, await ambiguous.Content.ReadAsStringAsync());

        Api.Geocoder.Enqueue(new Irma.Api.Features.Geocoding.GeocodeOutcome.Unavailable());
        var unavailable = await admin.PostAsJsonAsync("/api/v1/personnel/address-lookup", new { address = "1 Main St" });
        Assert.Equal(System.Net.HttpStatusCode.ServiceUnavailable, unavailable.StatusCode);
        ContractAssert.ResponseConforms("/personnel/address-lookup", "post", 503, await unavailable.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Validation_errors_conform_to_the_contract()
    {
        var admin = Api.CreateClient(TestUser.Admin());

        var response = await admin.PostAsJsonAsync("/api/v1/personnel", new { displayName = "", email = "nope" });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        ContractAssert.ResponseConforms("/personnel", "post", 400, await response.Content.ReadAsStringAsync());
    }
}
