using System.Net.Http.Json;
using Irma.Api.Tests.Integration;

namespace Irma.Api.Tests.Contract;

public sealed class EventsContractTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Event_address_conforms_to_the_contract()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        var input = ContractAssert.Schema("EventInput");
        var detail = ContractAssert.Schema("EventDetail");

        Assert.Contains("address", input.Properties.Keys);
        Assert.Contains("location", input.Properties.Keys);
        Assert.Contains("location", input.RequiredProperties);
        Assert.Contains(detail.AllOf, s => s.ActualSchema.Properties.ContainsKey("address"));

        var created = await admin.CreateEventAsync(address: "1 Main St, Town, ST 12345");
        ContractAssert.ResponseConforms("/events", "post", 201, created.GetRawText());
        var get = await admin.GetAsync($"/api/v1/events/{created.GetId()}");
        ContractAssert.ResponseConforms("/events/{id}", "get", 200, await get.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Event_endpoints_conform_to_the_contract()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        await admin.CreatePersonAsync("Near", "near@example.test", address: TestAddress.At(40.01, -75.0));
        await admin.CreatePersonAsync("Nowhere", "nowhere@example.test");

        var created = await admin.CreateEventAsync(label: "Training ground");
        ContractAssert.ResponseConforms("/events", "post", 201, created.GetRawText());
        var id = created.GetId();

        var get = await admin.GetAsync($"/api/v1/events/{id}");
        ContractAssert.ResponseConforms("/events/{id}", "get", 200, await get.Content.ReadAsStringAsync());

        var from = Uri.EscapeDataString(EventHelpers.Start.AddDays(-1).ToString("O"));
        var to = Uri.EscapeDataString(EventHelpers.Start.AddDays(1).ToString("O"));
        var list = await admin.GetAsync($"/api/v1/events?from={from}&to={to}");
        ContractAssert.ResponseConforms("/events", "get", 200, await list.Content.ReadAsStringAsync());

        var put = await admin.PutAsJsonAsync($"/api/v1/events/{id}", new
        {
            title = "Renamed",
            startsAt = EventHelpers.Start,
            endsAt = EventHelpers.Start.AddHours(4),
            location = new { latitude = 40.0, longitude = -75.0 },
            radiusMiles = 6,
        });
        ContractAssert.ResponseConforms("/events/{id}", "put", 200, await put.Content.ReadAsStringAsync());

        var cancel = await admin.PostAsync($"/api/v1/events/{id}/cancel", null);
        ContractAssert.ResponseConforms("/events/{id}/cancel", "post", 200, await cancel.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Validation_errors_conform_to_the_contract()
    {
        var admin = Api.CreateClient(TestUser.Admin());

        var response = await admin.PostAsJsonAsync("/api/v1/events", new { title = "", radiusMiles = 0 });

        Assert.Equal(System.Net.HttpStatusCode.BadRequest, response.StatusCode);
        ContractAssert.ResponseConforms("/events", "post", 400, await response.Content.ReadAsStringAsync());
    }
}
