using Irma.Api.Tests.Integration;

namespace Irma.Api.Tests.Contract;

public sealed class StalePersonnelContractTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Stale_list_conforms_to_the_contract_when_empty_and_when_populated()
    {
        var admin = Api.CreateClient(TestUser.Admin());

        var empty = await admin.GetAsync("/api/v1/personnel/stale");
        ContractAssert.ResponseConforms("/personnel/stale", "get", 200, await empty.Content.ReadAsStringAsync());

        var person = await admin.CreatePersonAsync("Stale Person", "stale@example.test");
        await Api.SetLastStatusUpdateAsync(person.GetId(), DateTimeOffset.UtcNow.AddMonths(-6));

        var populated = await admin.GetAsync("/api/v1/personnel/stale");
        ContractAssert.ResponseConforms("/personnel/stale", "get", 200, await populated.Content.ReadAsStringAsync());

        var filtered = await admin.GetAsync("/api/v1/personnel/stale?status=Red");
        ContractAssert.ResponseConforms("/personnel/stale", "get", 200, await filtered.Content.ReadAsStringAsync());
    }
}
