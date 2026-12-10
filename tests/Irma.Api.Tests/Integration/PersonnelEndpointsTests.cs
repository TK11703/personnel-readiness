using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Tests.Integration;

public sealed class PersonnelEndpointsTests(ApiFixture api) : ApiTestBase(api)
{
    private readonly TestUser _admin = TestUser.Admin();

    private HttpClient AdminClient => Api.CreateClient(_admin);

    [Fact]
    public async Task Administrator_creates_a_person_without_a_status_and_gets_Green_with_initial_history()
    {
        var person = await AdminClient.CreatePersonAsync("Grace Hopper", "grace@example.test");

        Assert.Equal("Green", person.Status());

        var history = await Api.WithDbAsync(db => db.StatusChanges.Where(s => s.PersonId == person.GetId()).ToListAsync());
        var initial = Assert.Single(history);
        Assert.Null(initial.PreviousStatus);
        Assert.Equal(Domain.ReadinessStatus.Green, initial.NewStatus);
        Assert.Equal(_admin.Oid, initial.ChangedByObjectId);
        Assert.Equal(_admin.Name, initial.ChangedByName);
    }

    [Fact]
    public async Task Create_keeps_an_explicit_status_including_Red()
    {
        var person = await AdminClient.CreatePersonAsync("Katherine Johnson", "kj@example.test", status: "Red");

        Assert.Equal("Red", person.Status());
    }

    [Fact]
    public async Task Duplicate_email_returns_409_regardless_of_case()
    {
        await AdminClient.CreatePersonAsync("First", "dup@example.test");

        var response = await AdminClient.PostAsJsonAsync("/api/v1/personnel", new { displayName = "Second", email = "DUP@example.test" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Invalid_input_returns_400_with_field_errors()
    {
        var response = await AdminClient.PostAsJsonAsync("/api/v1/personnel", new
        {
            displayName = "",
            email = "not-an-email",
            address = new string('a', 501),
        });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        var errors = body.GetProperty("errors");
        Assert.True(errors.TryGetProperty("DisplayName", out _));
        Assert.True(errors.TryGetProperty("Email", out _));
        Assert.True(errors.TryGetProperty("Address", out _));
    }

    [Fact]
    public async Task List_excludes_inactive_people_and_supports_status_filter_search_and_paging()
    {
        var admin = AdminClient;
        var a = await admin.CreatePersonAsync("Alice Anders", "alice@example.test", "Green");
        await admin.CreatePersonAsync("Bob Brown", "bob@example.test", "Red");
        await admin.CreatePersonAsync("Carol Clark", "carol@example.test", "Red");
        var removed = await admin.CreatePersonAsync("Dan Removed", "dan@example.test", "Red");
        await admin.DeleteAsync($"/api/v1/personnel/{removed.GetId()}");

        var reds = await GetPageAsync(admin, "?status=Red");
        Assert.Equal(2, reds.GetProperty("total").GetInt32());

        var search = await GetPageAsync(admin, "?search=alice");
        Assert.Equal([a.GetId()], search.GetProperty("items").EnumerateArray().Select(i => i.GetId()));

        var page2 = await GetPageAsync(admin, "?page=2&pageSize=2");
        Assert.Equal(3, page2.GetProperty("total").GetInt32());
        Assert.Equal(2, page2.GetProperty("page").GetInt32());
        Assert.Single(page2.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Get_returns_the_person_and_404_for_unknown_or_removed()
    {
        var admin = AdminClient;
        var person = await admin.CreatePersonAsync("Eve", "eve@example.test", address: TestAddress.At(10, 20));

        var ok = await admin.GetAsync($"/api/v1/personnel/{person.GetId()}");
        Assert.Equal(HttpStatusCode.OK, ok.StatusCode);
        var body = await ok.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal(10, body.GetProperty("location").GetProperty("latitude").GetDouble(), 6);
        Assert.Equal(20, body.GetProperty("location").GetProperty("longitude").GetDouble(), 6);

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/personnel/{Guid.NewGuid()}")).StatusCode);

        await admin.DeleteAsync($"/api/v1/personnel/{person.GetId()}");
        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/personnel/{person.GetId()}")).StatusCode);
    }

    [Fact]
    public async Task Update_changes_details_but_never_the_status()
    {
        var admin = AdminClient;
        var person = await admin.CreatePersonAsync("Frank", "frank@example.test", "Yellow");

        var response = await admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Frank Updated",
            email = "frank.updated@example.test",
            status = "Red",
            address = TestAddress.At(1.5, 2.5),
        });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Frank Updated", body.GetProperty("displayName").GetString());
        Assert.Equal("Yellow", body.Status());
        Assert.Equal(1.5, body.GetProperty("location").GetProperty("latitude").GetDouble(), 6);
    }

    [Fact]
    public async Task Update_to_an_existing_email_returns_409()
    {
        var admin = AdminClient;
        await admin.CreatePersonAsync("One", "one@example.test");
        var two = await admin.CreatePersonAsync("Two", "two@example.test");

        var response = await admin.PutAsJsonAsync($"/api/v1/personnel/{two.GetId()}", new { displayName = "Two", email = "one@example.test" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delete_deactivates_the_person_and_keeps_history()
    {
        var admin = AdminClient;
        var person = await admin.CreatePersonAsync("Gone", "gone@example.test");
        await admin.ChangeStatusAsync(person.GetId(), "Red", "before removal");

        var response = await admin.DeleteAsync($"/api/v1/personnel/{person.GetId()}");

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        var stored = await Api.WithDbAsync(db => db.People.SingleAsync(p => p.Id == person.GetId()));
        Assert.False(stored.IsActive);
        var historyCount = await Api.WithDbAsync(db => db.StatusChanges.CountAsync(s => s.PersonId == person.GetId()));
        Assert.Equal(2, historyCount);
    }

    [Fact]
    public async Task User_role_cannot_create_update_or_delete_but_can_read()
    {
        var person = await AdminClient.CreatePersonAsync("Target", "target@example.test");
        var user = Api.CreateClient(TestUser.User());

        Assert.Equal(HttpStatusCode.Forbidden,
            (await user.PostAsJsonAsync("/api/v1/personnel", new { displayName = "X", email = "x@example.test" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await user.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new { displayName = "X", email = "x@example.test" })).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden,
            (await user.DeleteAsync($"/api/v1/personnel/{person.GetId()}")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync("/api/v1/personnel")).StatusCode);
    }

    [Fact]
    public async Task Requests_without_a_token_return_401()
    {
        var anonymous = Api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync("/api/v1/personnel")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized,
            (await anonymous.PostAsJsonAsync("/api/v1/personnel", new { displayName = "X", email = "x@example.test" })).StatusCode);
    }

    private static async Task<JsonElement> GetPageAsync(HttpClient client, string query)
    {
        var response = await client.GetAsync($"/api/v1/personnel{query}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }
}
