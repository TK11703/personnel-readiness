using System.Net.Http.Json;
using Irma.Api.Tests.Integration;

namespace Irma.Api.Tests.Contract;

public sealed class DashboardContractTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Dashboard_conforms_to_the_contract_when_empty_and_when_populated()
    {
        var admin = Api.CreateClient(TestUser.Admin());

        var empty = await admin.GetAsync("/api/v1/dashboard");
        ContractAssert.ResponseConforms("/dashboard", "get", 200, await empty.Content.ReadAsStringAsync());

        var person = await admin.CreatePersonAsync("Dash Person", "dash@example.test");
        await admin.ChangeStatusAsync(person.GetId(), "Red", "contract");

        var stale = await admin.CreatePersonAsync("Stale Dash", "staledash@example.test");
        await Api.SetLastStatusUpdateAsync(stale.GetId(), DateTimeOffset.UtcNow.AddMonths(-6));

        var populated = await admin.GetAsync("/api/v1/dashboard");
        ContractAssert.ResponseConforms("/dashboard", "get", 200, await populated.Content.ReadAsStringAsync());
    }
}
