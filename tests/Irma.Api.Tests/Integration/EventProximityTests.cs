using System.Net.Http.Json;
using System.Text.Json;
using Irma.Api.Domain;
using NetTopologySuite.Geometries;

namespace Irma.Api.Tests.Integration;

/// <summary>
/// Event is at 40.0, -75.0. One degree of latitude is about 69 miles, so 0.05 degrees is about 3.45
/// miles and 0.2 degrees about 13.8 miles.
/// </summary>
public sealed class EventProximityTests(ApiFixture api) : ApiTestBase(api)
{
    private HttpClient Admin => Api.CreateClient(TestUser.Admin());

    private async Task SeedPeopleAsync()
    {
        var admin = Admin;
        await admin.CreatePersonAsync("Here", "here@example.test", "Green", address: TestAddress.At(40.0, -75.0));
        await admin.CreatePersonAsync("Near", "near@example.test", "Yellow", address: TestAddress.At(40.05, -75.0));
        await admin.CreatePersonAsync("Far", "far@example.test", "Red", address: TestAddress.At(40.2, -75.0));
        await admin.CreatePersonAsync("Nowhere", "nowhere@example.test", "Red");
    }

    [Fact]
    public async Task People_inside_the_radius_are_linked_nearest_first_with_status_and_distance()
    {
        await SeedPeopleAsync();

        var detail = await Admin.CreateEventAsync(radiusMiles: 5m);

        Assert.Equal(["Here", "Near"], detail.LinkedNames());
        var near = detail.GetProperty("linkedPersonnel")[1];
        Assert.Equal("Yellow", near.GetProperty("status").GetString());
        Assert.InRange(near.GetProperty("distanceMiles").GetDouble(), 3.3, 3.6);
        Assert.False(near.GetProperty("overlapsOtherEvent").GetBoolean());
        Assert.InRange(near.GetProperty("location").GetProperty("latitude").GetDouble(), 40.049, 40.051);
        Assert.InRange(near.GetProperty("location").GetProperty("longitude").GetDouble(), -75.001, -74.999);
    }

    [Fact]
    public async Task People_without_a_location_are_listed_separately()
    {
        await SeedPeopleAsync();

        var detail = await Admin.CreateEventAsync(radiusMiles: 50m);

        Assert.DoesNotContain("Nowhere", detail.LinkedNames());
        Assert.Equal(["Nowhere"], detail.UnknownNames());
        Assert.Equal(["Here", "Near", "Far"], detail.LinkedNames());
    }

    [Fact]
    public async Task A_person_exactly_on_the_boundary_is_included()
    {
        // Radius 0 (set directly; the API requires > 0) puts a co-located person exactly on the boundary.
        var admin = Admin;
        await admin.CreatePersonAsync("On The Line", "line@example.test", address: TestAddress.At(40.0, -75.0));
        await admin.CreatePersonAsync("Just Outside", "outside@example.test", address: TestAddress.At(40.0001, -75.0));
        var eventId = Guid.NewGuid();
        await Api.WithDbAsync(async db =>
        {
            db.Events.Add(new Event
            {
                Id = eventId,
                Title = "Boundary",
                StartsAt = EventHelpers.Start,
                EndsAt = EventHelpers.Start.AddHours(1),
                Location = new Point(-75.0, 40.0) { SRID = 4326 },
                RadiusMiles = 0m,
                CreatedAt = DateTimeOffset.UtcNow,
                UpdatedAt = DateTimeOffset.UtcNow,
            });
            await db.SaveChangesAsync();
        });

        var detail = await admin.GetEventAsync(eventId);

        Assert.Equal(["On The Line"], detail.LinkedNames());
    }

    [Fact]
    public async Task Removed_people_are_neither_linked_nor_listed_as_unknown()
    {
        var admin = Admin;
        var gone = await admin.CreatePersonAsync("Gone", "gone@example.test", address: TestAddress.At(40.0, -75.0));
        var goneUnknown = await admin.CreatePersonAsync("Gone Unknown", "gone2@example.test");
        await admin.DeleteAsync($"/api/v1/personnel/{gone.GetId()}");
        await admin.DeleteAsync($"/api/v1/personnel/{goneUnknown.GetId()}");

        var detail = await admin.CreateEventAsync();

        Assert.Empty(detail.LinkedNames());
        Assert.Empty(detail.UnknownNames());
    }

    [Fact]
    public async Task Links_recalculate_when_the_events_radius_or_location_changes()
    {
        await SeedPeopleAsync();
        var admin = Admin;
        var created = await admin.CreateEventAsync(radiusMiles: 5m);
        Assert.Equal(["Here", "Near"], created.LinkedNames());

        var widened = await admin.PutAsJsonAsync($"/api/v1/events/{created.GetId()}", new
        {
            title = "Field exercise",
            startsAt = EventHelpers.Start,
            endsAt = EventHelpers.Start.AddHours(8),
            location = new { latitude = 40.0, longitude = -75.0 },
            radiusMiles = 20m,
        });
        Assert.Equal(["Here", "Near", "Far"], (await widened.Content.ReadFromJsonAsync<JsonElement>()).LinkedNames());

        var moved = await admin.PutAsJsonAsync($"/api/v1/events/{created.GetId()}", new
        {
            title = "Field exercise",
            startsAt = EventHelpers.Start,
            endsAt = EventHelpers.Start.AddHours(8),
            location = new { latitude = 40.2, longitude = -75.0 },
            radiusMiles = 1m,
        });
        Assert.Equal(["Far"], (await moved.Content.ReadFromJsonAsync<JsonElement>()).LinkedNames());
    }

    [Fact]
    public async Task Links_recalculate_when_a_persons_location_changes()
    {
        var admin = Admin;
        var person = await admin.CreatePersonAsync("Mover", "mover@example.test", address: TestAddress.At(41.0, -75.0));
        var created = await admin.CreateEventAsync(radiusMiles: 5m);
        Assert.Empty(created.LinkedNames());

        await admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new
        {
            displayName = "Mover",
            email = "mover@example.test",
            address = TestAddress.At(40.01, -75.0),
        });

        Assert.Equal(["Mover"], (await admin.GetEventAsync(created.GetId())).LinkedNames());

        await admin.PutAsJsonAsync($"/api/v1/personnel/{person.GetId()}", new { displayName = "Mover", email = "mover@example.test", address = "" });
        var afterClear = await admin.GetEventAsync(created.GetId());
        Assert.Empty(afterClear.LinkedNames());
        Assert.Equal(["Mover"], afterClear.UnknownNames());
    }

    [Fact]
    public async Task A_person_linked_to_two_overlapping_events_is_flagged_on_both()
    {
        await SeedPeopleAsync();
        var admin = Admin;
        var first = await admin.CreateEventAsync("First", EventHelpers.Start, EventHelpers.Start.AddHours(4), radiusMiles: 5m);
        var second = await admin.CreateEventAsync("Second", EventHelpers.Start.AddHours(2), EventHelpers.Start.AddHours(6), radiusMiles: 1m);

        var firstDetail = await admin.GetEventAsync(first.GetId());
        var secondDetail = await admin.GetEventAsync(second.GetId());

        var firstFlags = firstDetail.GetProperty("linkedPersonnel").EnumerateArray()
            .ToDictionary(p => p.GetProperty("displayName").GetString()!, p => p.GetProperty("overlapsOtherEvent").GetBoolean());
        Assert.True(firstFlags["Here"]);   // inside both
        Assert.False(firstFlags["Near"]);  // only inside the first (3.45 miles > 1 mile)

        Assert.Equal(["Here"], secondDetail.LinkedNames());
        Assert.True(secondDetail.GetProperty("linkedPersonnel")[0].GetProperty("overlapsOtherEvent").GetBoolean());
    }

    [Fact]
    public async Task Back_to_back_events_and_cancelled_events_do_not_count_as_overlaps()
    {
        await SeedPeopleAsync();
        var admin = Admin;
        var first = await admin.CreateEventAsync("First", EventHelpers.Start, EventHelpers.Start.AddHours(2));
        await admin.CreateEventAsync("Back to back", EventHelpers.Start.AddHours(2), EventHelpers.Start.AddHours(4));
        var cancelled = await admin.CreateEventAsync("Cancelled", EventHelpers.Start, EventHelpers.Start.AddHours(2));
        await admin.PostAsync($"/api/v1/events/{cancelled.GetId()}/cancel", null);

        var detail = await admin.GetEventAsync(first.GetId());

        Assert.All(detail.GetProperty("linkedPersonnel").EnumerateArray(),
            p => Assert.False(p.GetProperty("overlapsOtherEvent").GetBoolean()));
    }
}
