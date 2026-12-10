using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Tests.Integration;

public sealed class EventsEndpointsTests(ApiFixture api) : ApiTestBase(api)
{
    private HttpClient Admin => Api.CreateClient(TestUser.Admin());

    private static object Input(string title = "Exercise", DateTimeOffset? start = null, DateTimeOffset? end = null, decimal radius = 5m) => new
    {
        title,
        startsAt = start ?? EventHelpers.Start,
        endsAt = end ?? (start ?? EventHelpers.Start).AddHours(2),
        location = new { latitude = 40.0, longitude = -75.0 },
        locationLabel = "HQ",
        radiusMiles = radius,
    };

    [Fact]
    public async Task Administrator_creates_edits_and_cancels_an_event()
    {
        var admin = Admin;
        var created = await admin.CreateEventAsync("Original", label: "Base");
        var id = created.GetId();
        Assert.False(created.GetProperty("isCancelled").GetBoolean());
        Assert.Equal("Base", created.GetProperty("locationLabel").GetString());

        var updated = await admin.PutAsJsonAsync($"/api/v1/events/{id}", Input("Renamed", radius: 7.5m));
        Assert.Equal(HttpStatusCode.OK, updated.StatusCode);
        var body = await updated.Content.ReadFromJsonAsync<JsonElement>();
        Assert.Equal("Renamed", body.GetProperty("title").GetString());
        Assert.Equal(7.5m, body.GetProperty("radiusMiles").GetDecimal());

        var cancelled = await admin.PostAsync($"/api/v1/events/{id}/cancel", null);
        Assert.Equal(HttpStatusCode.OK, cancelled.StatusCode);
        Assert.True((await cancelled.Content.ReadFromJsonAsync<JsonElement>()).GetProperty("isCancelled").GetBoolean());

        // Cancelling again is harmless, and editing never reactivates the event.
        Assert.Equal(HttpStatusCode.OK, (await admin.PostAsync($"/api/v1/events/{id}/cancel", null)).StatusCode);
        await admin.PutAsJsonAsync($"/api/v1/events/{id}", Input("Edited after cancel"));
        Assert.True((await admin.GetEventAsync(id)).GetProperty("isCancelled").GetBoolean());
    }

    [Fact]
    public async Task User_can_read_but_cannot_create_edit_or_cancel()
    {
        var created = await Admin.CreateEventAsync();
        var id = created.GetId();
        var user = Api.CreateClient(TestUser.User());

        Assert.Equal(HttpStatusCode.OK, (await user.GetAsync($"/api/v1/events/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsJsonAsync("/api/v1/events", Input())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PutAsJsonAsync($"/api/v1/events/{id}", Input())).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await user.PostAsync($"/api/v1/events/{id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Unauthenticated_requests_return_401()
    {
        var anonymous = Api.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync($"/api/v1/events/{Guid.NewGuid()}")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PostAsJsonAsync("/api/v1/events", Input())).StatusCode);
    }

    [Fact]
    public async Task Unknown_event_returns_404()
    {
        var admin = Admin;
        var id = Guid.NewGuid();

        Assert.Equal(HttpStatusCode.NotFound, (await admin.GetAsync($"/api/v1/events/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PutAsJsonAsync($"/api/v1/events/{id}", Input())).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await admin.PostAsync($"/api/v1/events/{id}/cancel", null)).StatusCode);
    }

    [Fact]
    public async Task Invalid_input_returns_400()
    {
        var admin = Admin;

        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/v1/events", Input(radius: 0m))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/v1/events", Input(start: EventHelpers.Start, end: EventHelpers.Start.AddHours(-1)))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest,
            (await admin.PostAsJsonAsync("/api/v1/events", new { title = "No place", startsAt = EventHelpers.Start, endsAt = EventHelpers.Start.AddHours(1), radiusMiles = 3 })).StatusCode);
    }

    [Fact]
    public async Task List_returns_events_overlapping_the_range_in_start_order_including_cancelled()
    {
        var admin = Admin;
        var day = (int d) => EventHelpers.Start.AddDays(d);
        await admin.CreateEventAsync("Before", day(-10), day(-9));
        var later = await admin.CreateEventAsync("Later", day(2), day(2).AddHours(3));
        await admin.CreateEventAsync("Earlier", day(0), day(0).AddHours(3));
        var cancelled = await admin.CreateEventAsync("Cancelled", day(1), day(1).AddHours(3));
        await admin.PostAsync($"/api/v1/events/{cancelled.GetId()}/cancel", null);
        await admin.CreateEventAsync("After", day(20), day(21));

        var response = await admin.GetAsync($"/api/v1/events?from={Uri.EscapeDataString(day(-1).ToString("O"))}&to={Uri.EscapeDataString(day(5).ToString("O"))}");
        var events = (await response.Content.ReadFromJsonAsync<JsonElement>()).EnumerateArray().ToList();

        Assert.Equal(["Earlier", "Cancelled", "Later"], events.Select(e => e.GetProperty("title").GetString()));
        Assert.True(events[1].GetProperty("isCancelled").GetBoolean());
        Assert.Equal(later.GetId(), events[2].GetId());
    }

    [Fact]
    public async Task List_returns_400_when_the_range_is_reversed_or_missing()
    {
        var admin = Admin;
        var from = Uri.EscapeDataString(EventHelpers.Start.ToString("O"));
        var to = Uri.EscapeDataString(EventHelpers.Start.AddDays(-1).ToString("O"));

        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync($"/api/v1/events?from={from}&to={to}")).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await admin.GetAsync("/api/v1/events")).StatusCode);
    }

    [Fact]
    public async Task Cancelled_events_leave_the_dashboards_upcoming_list()
    {
        var admin = Admin;
        var soon = DateTimeOffset.UtcNow.AddDays(2);
        var created = await admin.CreateEventAsync("Soon", soon, soon.AddHours(2));

        var before = await (await admin.GetAsync("/api/v1/dashboard")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Single(before.GetProperty("upcomingEvents").EnumerateArray());

        await admin.PostAsync($"/api/v1/events/{created.GetId()}/cancel", null);

        var after = await (await admin.GetAsync("/api/v1/dashboard")).Content.ReadFromJsonAsync<JsonElement>();
        Assert.Empty(after.GetProperty("upcomingEvents").EnumerateArray());
        Assert.True(await Api.WithDbAsync(db => db.Events.AnyAsync(e => e.IsCancelled)));
    }
}
