using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Irma.Api.Domain;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

namespace Irma.Api.Tests.Integration;

public sealed class EventAddressTests(ApiFixture api) : ApiTestBase(api)
{
    private HttpClient Admin => Api.CreateClient(TestUser.Admin());

    private static object Body(string? address, object? location = null, bool includeAddress = true)
    {
        var loc = location ?? new { latitude = 40.0, longitude = -75.0 };
        return includeAddress
            ? new { title = "Exercise", startsAt = EventHelpers.Start, endsAt = EventHelpers.Start.AddHours(2), location = loc, radiusMiles = 5m, address }
            : new { title = "Exercise", startsAt = EventHelpers.Start, endsAt = EventHelpers.Start.AddHours(2), location = loc, radiusMiles = 5m, address = (string?)null };
    }

    private Task<Event> LoadAsync(Guid id) => Api.WithDbAsync(db => db.Events.AsNoTracking().SingleAsync(e => e.Id == id));

    [Fact]
    public async Task Create_stores_and_returns_the_address_trimmed()
    {
        var created = await Admin.CreateEventAsync(address: "  1 Main St, Town, ST 12345  ");

        Assert.Equal("1 Main St, Town, ST 12345", created.GetProperty("address").GetString());
        Assert.Equal("1 Main St, Town, ST 12345", (await LoadAsync(created.GetId())).Address);
        var get = await Admin.GetEventAsync(created.GetId());
        Assert.Equal("1 Main St, Town, ST 12345", get.GetProperty("address").GetString());
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task A_missing_or_blank_address_is_stored_as_null(string? address)
    {
        var created = await Admin.CreateEventAsync(address: address);

        Assert.Equal(JsonValueKind.Null, created.GetProperty("address").ValueKind);
        Assert.Null((await LoadAsync(created.GetId())).Address);
    }

    [Fact]
    public async Task Update_replaces_the_address_and_null_clears_it()
    {
        var created = await Admin.CreateEventAsync(address: "1 Main St");
        var id = created.GetId();

        var replaced = await Admin.PutAsJsonAsync($"/api/v1/events/{id}", Body("9 Elm St"));
        Assert.Equal(HttpStatusCode.OK, replaced.StatusCode);
        Assert.Equal("9 Elm St", (await LoadAsync(id)).Address);

        var cleared = await Admin.PutAsJsonAsync($"/api/v1/events/{id}", Body(null, includeAddress: false));
        Assert.Equal(HttpStatusCode.OK, cleared.StatusCode);
        Assert.Null((await LoadAsync(id)).Address);
    }

    [Fact]
    public async Task Coordinates_are_still_required_and_range_checked()
    {
        var noLocation = await Admin.PostAsJsonAsync("/api/v1/events", new
        {
            title = "Exercise",
            startsAt = EventHelpers.Start,
            endsAt = EventHelpers.Start.AddHours(2),
            radiusMiles = 5m,
            address = "1 Main St",
        });
        var badLatitude = await Admin.PostAsJsonAsync("/api/v1/events", Body("1 Main St", new { latitude = 91.0, longitude = 0.0 }));

        Assert.Equal(HttpStatusCode.BadRequest, noLocation.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, badLatitude.StatusCode);
        Assert.Empty(await Api.WithDbAsync(db => db.Events.ToListAsync()));
    }

    [Fact]
    public async Task Addresses_are_limited_to_500_characters_and_reject_control_characters()
    {
        var atLimit = await Admin.PostAsJsonAsync("/api/v1/events", Body(new string('a', 500)));
        var tooLong = await Admin.PostAsJsonAsync("/api/v1/events", Body(new string('a', 501)));
        var control = await Admin.PostAsJsonAsync("/api/v1/events", Body("1 Main St\u0007"));

        Assert.Equal(HttpStatusCode.Created, atLimit.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, control.StatusCode);
        Assert.True((await tooLong.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("errors").TryGetProperty("Address", out _));
    }

    [Fact]
    public async Task The_address_does_not_affect_which_personnel_are_linked()
    {
        await Admin.CreatePersonAsync("Near", "near@example.test", address: TestAddress.At(40.01, -75.0));
        await Admin.CreatePersonAsync("Far", "far@example.test", address: TestAddress.At(41.0, -75.0));

        var detail = await Admin.CreateEventAsync(radiusMiles: 5m, address: "Somewhere else entirely, Alaska");

        Assert.Equal(["Near"], detail.LinkedNames());
    }

    [Fact]
    public async Task An_event_without_an_address_keeps_its_coordinates_and_links_personnel()
    {
        await Admin.CreatePersonAsync("Near", "near@example.test", address: TestAddress.At(40.01, -75.0));
        var id = Guid.NewGuid();
        await Api.WithDbAsync(async db =>
        {
            db.Events.Add(new Event
            {
                Id = id,
                Title = "Legacy",
                StartsAt = EventHelpers.Start,
                EndsAt = EventHelpers.Start.AddHours(2),
                Location = new Point(-75.0, 40.0) { SRID = 4326 },
                RadiusMiles = 5m,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        });

        var detail = await Admin.GetEventAsync(id);

        Assert.Equal(JsonValueKind.Null, detail.GetProperty("address").ValueKind);
        Assert.Equal(40.0, detail.GetProperty("location").GetProperty("latitude").GetDouble(), 6);
        Assert.Equal(["Near"], detail.LinkedNames());

        var renamed = await Admin.PutAsJsonAsync($"/api/v1/events/{id}", Body(null, includeAddress: false));
        Assert.Equal(HttpStatusCode.OK, renamed.StatusCode);
        Assert.Equal(40.0, (await LoadAsync(id)).Location.Y, 6);
    }

    [Fact]
    public async Task Only_administrators_can_create_or_edit_events()
    {
        var created = await Admin.CreateEventAsync();
        var user = Api.CreateClient(TestUser.User());

        var create = await user.PostAsJsonAsync("/api/v1/events", Body("1 Main St"));
        var update = await user.PutAsJsonAsync($"/api/v1/events/{created.GetId()}", Body("1 Main St"));

        Assert.Equal(HttpStatusCode.Forbidden, create.StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, update.StatusCode);
    }
}
