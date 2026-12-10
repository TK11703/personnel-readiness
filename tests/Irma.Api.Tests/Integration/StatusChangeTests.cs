using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Tests.Integration;

public sealed class StatusChangeTests(ApiFixture api) : ApiTestBase(api)
{
    private async Task<Guid> NewPersonAsync(string email = "target@example.test", string? status = null) =>
        (await Api.CreateClient(TestUser.Admin()).CreatePersonAsync("Target Person", email, status)).GetId();

    [Fact]
    public async Task User_changes_another_persons_status_and_history_records_who_what_and_when()
    {
        var id = await NewPersonAsync();
        var user = TestUser.User("Una User", "una@example.test");

        var updated = await Api.CreateClient(user).ChangeStatusAsync(id, "Yellow", "needs paperwork");

        Assert.Equal("Yellow", updated.Status());
        var history = await GetHistoryAsync(user, id);
        Assert.Equal(2, history.Count);

        var latest = history[0];
        Assert.Equal("Green", latest.GetProperty("previousStatus").GetString());
        Assert.Equal("Yellow", latest.GetProperty("newStatus").GetString());
        Assert.Equal("needs paperwork", latest.GetProperty("note").GetString());
        Assert.Equal("Una User", latest.GetProperty("changedByName").GetString());
        Assert.True(latest.GetProperty("changedAt").GetDateTimeOffset() > DateTimeOffset.UtcNow.AddMinutes(-5));

        Assert.Equal(JsonValueKind.Null, history[1].GetProperty("previousStatus").ValueKind);
    }

    [Fact]
    public async Task History_is_newest_first()
    {
        var id = await NewPersonAsync();
        var user = Api.CreateClient(TestUser.User());
        await user.ChangeStatusAsync(id, "Yellow");
        await user.ChangeStatusAsync(id, "Red");

        var history = await GetHistoryAsync(TestUser.User(), id);

        Assert.Equal(["Red", "Yellow", "Green"], history.Select(h => h.GetProperty("newStatus").GetString()));
    }

    [Fact]
    public async Task Status_does_not_change_with_time_or_other_edits()
    {
        var id = await NewPersonAsync();
        await Api.CreateClient(TestUser.User()).ChangeStatusAsync(id, "Red");
        var yearAgo = DateTimeOffset.UtcNow.AddYears(-1);
        await Api.WithDbAsync(db => db.People.Where(p => p.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAt, yearAgo)));
        await Api.WithDbAsync(db => db.StatusChanges.Where(c => c.PersonId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(c => c.ChangedAt, yearAgo)));

        var admin = Api.CreateClient(TestUser.Admin());
        await admin.PutAsJsonAsync($"/api/v1/personnel/{id}", new { displayName = "Renamed", email = "target@example.test" });
        var person = await (await admin.GetAsync($"/api/v1/personnel/{id}")).Content.ReadFromJsonAsync<JsonElement>();

        Assert.Equal("Red", person.Status());
    }

    [Fact]
    public async Task Concurrent_changes_both_appear_in_history_and_the_later_one_wins()
    {
        var id = await NewPersonAsync();
        var client = Api.CreateClient(TestUser.User());

        await Task.WhenAll(
            client.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Red" }),
            client.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Yellow" }));

        var history = await GetHistoryAsync(TestUser.User(), id);
        Assert.Equal(3, history.Count);
        var current = await Api.WithDbAsync(db => db.People.Where(p => p.Id == id).Select(p => p.Status).SingleAsync());
        Assert.Equal(history[0].GetProperty("newStatus").GetString(), current.ToString());
    }

    [Fact]
    public async Task Invalid_status_or_note_returns_400()
    {
        var id = await NewPersonAsync();
        var client = Api.CreateClient(TestUser.User());

        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Purple" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { note = "no status" })).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await client.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Red", note = new string('x', 1001) })).StatusCode);

        var accepted = await client.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Red", note = new string('x', 1000) });
        Assert.Equal(HttpStatusCode.OK, accepted.StatusCode);
    }

    [Fact]
    public async Task Unknown_or_inactive_person_returns_404()
    {
        var id = await NewPersonAsync();
        await Api.CreateClient(TestUser.Admin()).DeleteAsync($"/api/v1/personnel/{id}");
        var client = Api.CreateClient(TestUser.User());

        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync($"/api/v1/personnel/{Guid.NewGuid()}/status", new { status = "Red" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound,
            (await client.PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Red" })).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync($"/api/v1/personnel/{id}/status-history")).StatusCode);
    }

    [Fact]
    public async Task Requests_without_a_token_return_401()
    {
        var id = await NewPersonAsync();

        Assert.Equal(HttpStatusCode.Unauthorized,
            (await Api.CreateClient().PutAsJsonAsync($"/api/v1/personnel/{id}/status", new { status = "Red" })).StatusCode);
    }

    private async Task<List<JsonElement>> GetHistoryAsync(TestUser user, Guid id)
    {
        var response = await Api.CreateClient(user).GetAsync($"/api/v1/personnel/{id}/status-history");
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();
    }
}
