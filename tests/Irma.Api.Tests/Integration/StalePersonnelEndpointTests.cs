using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Irma.Api.Tests.Integration;

public sealed class StalePersonnelEndpointTests(ApiFixture api) : ApiTestBase(api)
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-10T12:00:00Z");
    private static readonly DateTimeOffset Cutoff = Now.AddMonths(-3);

    private HttpClient Admin => Api.CreateClient(TestUser.Admin());

    private async Task<JsonElement> GetStaleAsync(string query = "", HttpClient? client = null)
    {
        var response = await (client ?? Api.CreateClient(TestUser.User())).GetAsync($"/api/v1/personnel/stale{query}");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static string[] Names(JsonElement page) =>
        page.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("displayName").GetString()!).ToArray();

    private async Task<Guid> AddPersonAsync(string name, DateTimeOffset lastUpdate, string status = "Green")
    {
        Api.Clock.SetUtcNow(Now);
        var person = await Admin.CreatePersonAsync(name, $"{name.Replace(' ', '.').ToLowerInvariant()}@example.test", status);
        await Api.SetLastStatusUpdateAsync(person.GetId(), lastUpdate);
        return person.GetId();
    }

    [Fact]
    public async Task Only_people_whose_last_update_is_older_than_the_threshold_are_returned()
    {
        await AddPersonAsync("Old Update", Now.AddMonths(-4));
        await AddPersonAsync("Recent Update", Now.AddDays(-14));

        var page = await GetStaleAsync();

        Assert.Equal(["Old Update"], Names(page));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
        Assert.Equal(3, page.GetProperty("thresholdMonths").GetInt32());
        var item = page.GetProperty("items")[0];
        Assert.Equal("Green", item.GetProperty("status").GetString());
        Assert.Equal(Now.AddMonths(-4), item.GetProperty("lastStatusUpdateAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task Results_are_ordered_longest_overdue_first_then_by_name()
    {
        await AddPersonAsync("Carol", Now.AddMonths(-5));
        await AddPersonAsync("Alice", Now.AddMonths(-9));
        await AddPersonAsync("Bob", Now.AddMonths(-5));

        Assert.Equal(["Alice", "Bob", "Carol"], Names(await GetStaleAsync()));
    }

    [Fact]
    public async Task A_person_who_never_changed_status_is_measured_from_the_date_they_were_added()
    {
        Api.Clock.SetUtcNow(Now);
        var old = await Admin.CreatePersonAsync("Added Long Ago", "old@example.test");
        var recent = await Admin.CreatePersonAsync("Added Lately", "recent@example.test");
        await Api.RemoveStatusHistoryAsync(old.GetId(), Now.AddMonths(-4));
        await Api.RemoveStatusHistoryAsync(recent.GetId(), Now.AddDays(-10));

        var page = await GetStaleAsync();

        Assert.Equal(["Added Long Ago"], Names(page));
        Assert.Equal(Now.AddMonths(-4), page.GetProperty("items")[0].GetProperty("lastStatusUpdateAt").GetDateTimeOffset());
    }

    [Fact]
    public async Task A_last_update_exactly_at_the_cutoff_is_not_stale_and_one_second_earlier_is()
    {
        await AddPersonAsync("At Cutoff", Cutoff);
        await AddPersonAsync("Just Before", Cutoff.AddSeconds(-1));

        Assert.Equal(["Just Before"], Names(await GetStaleAsync()));
    }

    [Fact]
    public async Task Changing_status_removes_the_person_even_to_the_same_status()
    {
        var id = await AddPersonAsync("Updated Soon", Now.AddMonths(-6), "Yellow");
        Assert.Equal(["Updated Soon"], Names(await GetStaleAsync()));

        await Admin.ChangeStatusAsync(id, "Yellow", "still yellow");

        Assert.Empty(Names(await GetStaleAsync()));
    }

    [Fact]
    public async Task Editing_name_email_or_address_does_not_make_a_stale_person_fresh()
    {
        var id = await AddPersonAsync("Edited Person", Now.AddMonths(-6));

        var response = await Admin.PutAsJsonAsync($"/api/v1/personnel/{id}", new
        {
            displayName = "Edited Person Renamed",
            email = "renamed@example.test",
        });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        Assert.Equal(["Edited Person Renamed"], Names(await GetStaleAsync()));
    }

    [Fact]
    public async Task Deactivated_people_are_excluded()
    {
        var id = await AddPersonAsync("Removed Person", Now.AddMonths(-6));
        await AddPersonAsync("Still Here", Now.AddMonths(-6));

        var response = await Admin.DeleteAsync($"/api/v1/personnel/{id}");
        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);

        Assert.Equal(["Still Here"], Names(await GetStaleAsync()));
    }

    [Fact]
    public async Task Status_does_not_decide_staleness_only_the_last_update_does()
    {
        await AddPersonAsync("Red And Recent", Now.AddDays(-3), "Red");
        await AddPersonAsync("Green And Old", Now.AddMonths(-5), "Green");

        Assert.Equal(["Green And Old"], Names(await GetStaleAsync()));
    }

    [Fact]
    public async Task The_configured_threshold_decides_who_is_stale()
    {
        await AddPersonAsync("Forty Days", Now.AddDays(-40));

        Assert.Empty(Names(await GetStaleAsync()));

        var oneMonth = Api.CreateClient(
            TestUser.User(),
            new Dictionary<string, string?> { ["StatusFreshness:StaleAfterMonths"] = "1" });
        var page = await GetStaleAsync(client: oneMonth);

        Assert.Equal(["Forty Days"], Names(page));
        Assert.Equal(1, page.GetProperty("thresholdMonths").GetInt32());
    }

    [Fact]
    public async Task Results_are_paged_with_a_total_and_a_default_page_size_of_50()
    {
        for (var i = 0; i < 5; i++)
        {
            await AddPersonAsync($"Person {i}", Now.AddMonths(-4).AddDays(-i));
        }

        var first = await GetStaleAsync("?page=1&pageSize=2");
        var last = await GetStaleAsync("?page=3&pageSize=2");
        var defaults = await GetStaleAsync();

        Assert.Equal(["Person 4", "Person 3"], Names(first));
        Assert.Equal(5, first.GetProperty("total").GetInt32());
        Assert.Equal(1, first.GetProperty("page").GetInt32());
        Assert.Equal(2, first.GetProperty("pageSize").GetInt32());
        Assert.Equal(["Person 0"], Names(last));
        Assert.Equal(50, defaults.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task Page_and_page_size_are_clamped()
    {
        await AddPersonAsync("Only", Now.AddMonths(-4));

        var page = await GetStaleAsync("?page=0&pageSize=1000");

        Assert.Equal(1, page.GetProperty("page").GetInt32());
        Assert.Equal(200, page.GetProperty("pageSize").GetInt32());
    }

    [Fact]
    public async Task An_empty_result_has_no_items_and_a_zero_total()
    {
        var page = await GetStaleAsync();

        Assert.Empty(Names(page));
        Assert.Equal(0, page.GetProperty("total").GetInt32());
    }

    [Theory]
    [InlineData("Red", "Stale Red")]
    [InlineData("Yellow", "Stale Yellow")]
    [InlineData("Green", "Stale Green")]
    public async Task The_status_filter_returns_only_stale_people_with_that_status(string status, string expected)
    {
        await AddPersonAsync("Stale Red", Now.AddMonths(-4), "Red");
        await AddPersonAsync("Stale Yellow", Now.AddMonths(-5), "Yellow");
        await AddPersonAsync("Stale Green", Now.AddMonths(-6), "Green");
        await AddPersonAsync("Fresh Red", Now.AddDays(-2), "Red");

        var page = await GetStaleAsync($"?status={status}");

        Assert.Equal([expected], Names(page));
        Assert.Equal(1, page.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Without_a_status_filter_everyone_stale_is_returned()
    {
        await AddPersonAsync("Stale Red", Now.AddMonths(-4), "Red");
        await AddPersonAsync("Stale Green", Now.AddMonths(-6), "Green");

        Assert.Equal(["Stale Green", "Stale Red"], Names(await GetStaleAsync()));
    }

    [Fact]
    public async Task An_unknown_status_is_rejected()
    {
        var response = await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/personnel/stale?status=Blue");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task The_status_filter_combines_with_paging()
    {
        for (var i = 0; i < 3; i++)
        {
            await AddPersonAsync($"Red {i}", Now.AddMonths(-4).AddDays(-i), "Red");
            await AddPersonAsync($"Green {i}", Now.AddMonths(-4).AddDays(-i), "Green");
        }

        var second = await GetStaleAsync("?status=Red&page=2&pageSize=2");

        Assert.Equal(["Red 0"], Names(second));
        Assert.Equal(3, second.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Users_and_administrators_can_read_it_and_others_cannot()
    {
        Assert.Equal(HttpStatusCode.OK, (await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/personnel/stale")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Api.CreateClient(TestUser.Admin()).GetAsync("/api/v1/personnel/stale")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Api.CreateClient().GetAsync("/api/v1/personnel/stale")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Api.CreateClient(TestUser.NoRole()).GetAsync("/api/v1/personnel/stale")).StatusCode);
    }
}
