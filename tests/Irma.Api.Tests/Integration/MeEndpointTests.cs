using System.Net.Http.Json;
using System.Text.Json;
using Irma.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Tests.Integration;

public sealed class MeEndpointTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Returns_display_name_email_and_roles()
    {
        var user = TestUser.User("Ada Lovelace", "ada@example.test");

        var body = await GetMeAsync(user);

        Assert.Equal("Ada Lovelace", body.GetProperty("displayName").GetString());
        Assert.Equal("ada@example.test", body.GetProperty("email").GetString());
        Assert.Equal(["User"], body.GetProperty("roles").EnumerateArray().Select(r => r.GetString()));
    }

    [Fact]
    public async Task PersonId_is_null_when_no_person_matches()
    {
        var body = await GetMeAsync(TestUser.User());

        Assert.Equal(JsonValueKind.Null, body.GetProperty("personId").ValueKind);
    }

    [Fact]
    public async Task Person_is_matched_by_object_id_first()
    {
        var user = TestUser.User(email: "other@example.test");
        var personId = Guid.NewGuid();
        await Api.WithDbAsync(async db =>
        {
            db.People.Add(NewPerson(personId, "Matched By Oid", "someone-else@example.test", user.Oid));
            await db.SaveChangesAsync();
        });

        var body = await GetMeAsync(user);

        Assert.Equal(personId, body.GetProperty("personId").GetGuid());
    }

    [Fact]
    public async Task Person_is_matched_by_email_and_object_id_is_stored()
    {
        var user = TestUser.User(email: "Match@Example.Test");
        var personId = Guid.NewGuid();
        await Api.WithDbAsync(async db =>
        {
            db.People.Add(NewPerson(personId, "Matched By Email", "match@example.test", null));
            await db.SaveChangesAsync();
        });

        var body = await GetMeAsync(user);

        Assert.Equal(personId, body.GetProperty("personId").GetGuid());
        var stored = await Api.WithDbAsync(db =>
            db.People.Where(p => p.Id == personId).Select(p => p.EntraObjectId).SingleAsync());
        Assert.Equal(user.Oid, stored);
    }

    private async Task<JsonElement> GetMeAsync(TestUser user)
    {
        var response = await Api.CreateClient(user).GetAsync("/api/v1/me");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    private static Person NewPerson(Guid id, string name, string email, Guid? oid) => new()
    {
        Id = id,
        DisplayName = name,
        Email = email,
        EntraObjectId = oid,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };
}
