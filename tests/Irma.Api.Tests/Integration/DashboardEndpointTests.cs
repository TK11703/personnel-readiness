using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Irma.Api.Domain;
using NetTopologySuite.Geometries;

namespace Irma.Api.Tests.Integration;

public sealed class DashboardEndpointTests(ApiFixture api) : ApiTestBase(api)
{
    private static Point Point(double lat, double lon) => new(lon, lat) { SRID = 4326 };

    private async Task<JsonElement> GetDashboardAsync(TestUser? user = null)
    {
        var response = await Api.CreateClient(user ?? TestUser.User()).GetAsync("/api/v1/dashboard");
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    [Fact]
    public async Task Counts_match_the_data_and_sum_to_total_excluding_inactive_people()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        for (var i = 0; i < 3; i++) await admin.CreatePersonAsync($"G{i}", $"g{i}@example.test", "Green");
        for (var i = 0; i < 2; i++) await admin.CreatePersonAsync($"Y{i}", $"y{i}@example.test", "Yellow");
        await admin.CreatePersonAsync("R0", "r0@example.test", "Red");
        var removed = await admin.CreatePersonAsync("R1", "r1@example.test", "Red");
        await admin.DeleteAsync($"/api/v1/personnel/{removed.GetId()}");

        var counts = (await GetDashboardAsync()).GetProperty("counts");

        Assert.Equal(1, counts.GetProperty("red").GetInt32());
        Assert.Equal(2, counts.GetProperty("yellow").GetInt32());
        Assert.Equal(3, counts.GetProperty("green").GetInt32());
        Assert.Equal(6, counts.GetProperty("total").GetInt32());
    }

    [Fact]
    public async Task Empty_database_returns_zero_counts_and_empty_lists()
    {
        var dashboard = await GetDashboardAsync();

        Assert.Equal(0, dashboard.GetProperty("counts").GetProperty("total").GetInt32());
        Assert.Empty(dashboard.GetProperty("recentChanges").EnumerateArray());
        Assert.Empty(dashboard.GetProperty("upcomingEvents").EnumerateArray());
    }

    [Fact]
    public async Task Recent_changes_are_the_ten_newest_with_person_names_and_skip_removed_people()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        Guid? last = null;
        for (var i = 0; i < 12; i++)
        {
            var person = await admin.CreatePersonAsync($"Person {i:00}", $"p{i}@example.test");
            last = person.GetId();
        }

        await admin.ChangeStatusAsync(last!.Value, "Red", "latest");
        var gone = await admin.CreatePersonAsync("Removed", "removed@example.test");
        await admin.DeleteAsync($"/api/v1/personnel/{gone.GetId()}");

        var recent = (await GetDashboardAsync()).GetProperty("recentChanges").EnumerateArray().ToList();

        Assert.Equal(10, recent.Count);
        Assert.Equal("Person 11", recent[0].GetProperty("personName").GetString());
        Assert.Equal("Red", recent[0].GetProperty("newStatus").GetString());
        Assert.Equal("latest", recent[0].GetProperty("note").GetString());
        Assert.DoesNotContain(recent, r => r.GetProperty("personName").GetString() == "Removed");
        var times = recent.Select(r => r.GetProperty("changedAt").GetDateTimeOffset()).ToList();
        Assert.Equal(times.OrderByDescending(t => t), times);
    }

    [Fact]
    public async Task Upcoming_events_are_future_non_cancelled_ordered_by_start_and_limited_to_ten()
    {
        var now = DateTimeOffset.UtcNow;
        await Api.WithDbAsync(async db =>
        {
            db.Events.Add(NewEvent("Past", now.AddDays(-2)));
            db.Events.Add(NewEvent("Cancelled", now.AddDays(1), cancelled: true));
            for (var i = 12; i >= 1; i--) db.Events.Add(NewEvent($"Future {i:00}", now.AddDays(i)));
            await db.SaveChangesAsync();
        });

        var upcoming = (await GetDashboardAsync()).GetProperty("upcomingEvents").EnumerateArray().ToList();

        Assert.Equal(10, upcoming.Count);
        Assert.Equal("Future 01", upcoming[0].GetProperty("title").GetString());
        Assert.Equal("Future 10", upcoming[9].GetProperty("title").GetString());
        Assert.DoesNotContain(upcoming, e => e.GetProperty("title").GetString() is "Past" or "Cancelled");
    }

    [Fact]
    public async Task Upcoming_events_report_their_radius_and_how_many_people_and_Red_people_are_inside_it()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        await admin.CreatePersonAsync("Here", "here@example.test", "Red", address: TestAddress.At(40.0, -75.0));
        await admin.CreatePersonAsync("Near", "near@example.test", "Green", address: TestAddress.At(40.05, -75.0));
        await admin.CreatePersonAsync("Far", "far@example.test", "Red", address: TestAddress.At(40.2, -75.0));
        await admin.CreatePersonAsync("Nowhere", "nowhere@example.test", "Red");
        await admin.CreateEventAsync(radiusMiles: 5m, label: "Training ground");

        var upcoming = (await GetDashboardAsync()).GetProperty("upcomingEvents")[0];

        Assert.Equal(5m, upcoming.GetProperty("radiusMiles").GetDecimal());
        Assert.Equal("Training ground", upcoming.GetProperty("locationLabel").GetString());
        Assert.Equal(2, upcoming.GetProperty("linkedCount").GetInt32());
        Assert.Equal(1, upcoming.GetProperty("redCount").GetInt32());
    }

    [Fact]
    public async Task Needs_attention_is_empty_with_the_threshold_on_an_empty_database()
    {
        var needsAttention = (await GetDashboardAsync()).GetProperty("needsAttention");

        Assert.Equal(3, needsAttention.GetProperty("thresholdMonths").GetInt32());
        Assert.Equal(0, needsAttention.GetProperty("total").GetInt32());
        Assert.Empty(needsAttention.GetProperty("items").EnumerateArray());
    }

    [Fact]
    public async Task Needs_attention_lists_stale_people_of_any_status_and_not_recently_updated_Red_people()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        var now = DateTimeOffset.UtcNow;
        var recentRed = await admin.CreatePersonAsync("Red Recent", "redrecent@example.test", "Red");
        var oldGreen = await admin.CreatePersonAsync("Green Old", "greenold@example.test", "Green");
        var oldRed = await admin.CreatePersonAsync("Red Old", "redold@example.test", "Red");
        await Api.SetLastStatusUpdateAsync(recentRed.GetId(), now.AddDays(-5));
        await Api.SetLastStatusUpdateAsync(oldGreen.GetId(), now.AddMonths(-5));
        await Api.SetLastStatusUpdateAsync(oldRed.GetId(), now.AddMonths(-8));

        var needsAttention = (await GetDashboardAsync()).GetProperty("needsAttention");
        var items = needsAttention.GetProperty("items").EnumerateArray().ToList();

        Assert.Equal(2, needsAttention.GetProperty("total").GetInt32());
        Assert.Equal(["Red Old", "Green Old"], items.Select(i => i.GetProperty("displayName").GetString()));
        Assert.Equal(oldRed.GetId(), items[0].GetProperty("personId").GetGuid());
        Assert.Equal("Red", items[0].GetProperty("status").GetString());
        Assert.Equal(now.AddMonths(-8), items[0].GetProperty("lastStatusUpdateAt").GetDateTimeOffset(), TimeSpan.FromMilliseconds(1));
    }

    [Fact]
    public async Task Needs_attention_shows_the_six_longest_overdue_while_the_total_counts_everyone_stale()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 8; i++)
        {
            var person = await admin.CreatePersonAsync($"Stale {i}", $"stale{i}@example.test");
            await Api.SetLastStatusUpdateAsync(person.GetId(), now.AddMonths(-4).AddDays(-i));
        }

        var needsAttention = (await GetDashboardAsync()).GetProperty("needsAttention");
        var names = needsAttention.GetProperty("items").EnumerateArray().Select(i => i.GetProperty("displayName").GetString());

        Assert.Equal(8, needsAttention.GetProperty("total").GetInt32());
        Assert.Equal(["Stale 7", "Stale 6", "Stale 5", "Stale 4", "Stale 3", "Stale 2"], names);
    }

    [Fact]
    public async Task Needs_attention_total_equals_the_stale_list_total_and_skips_removed_people()
    {
        var admin = Api.CreateClient(TestUser.Admin());
        var now = DateTimeOffset.UtcNow;
        for (var i = 0; i < 3; i++)
        {
            var person = await admin.CreatePersonAsync($"Stale {i}", $"stale{i}@example.test");
            await Api.SetLastStatusUpdateAsync(person.GetId(), now.AddMonths(-6));
        }

        var removed = await admin.CreatePersonAsync("Removed", "removed2@example.test");
        await Api.SetLastStatusUpdateAsync(removed.GetId(), now.AddMonths(-6));
        await admin.DeleteAsync($"/api/v1/personnel/{removed.GetId()}");

        var dashboardTotal = (await GetDashboardAsync()).GetProperty("needsAttention").GetProperty("total").GetInt32();
        var list = await admin.GetFromJsonAsync<JsonElement>("/api/v1/personnel/stale");

        Assert.Equal(3, dashboardTotal);
        Assert.Equal(list.GetProperty("total").GetInt32(), dashboardTotal);
    }

    [Fact]
    public async Task User_and_Administrator_are_allowed_and_anonymous_is_not()
    {
        Assert.Equal(HttpStatusCode.OK, (await Api.CreateClient(TestUser.User()).GetAsync("/api/v1/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Api.CreateClient(TestUser.Admin()).GetAsync("/api/v1/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await Api.CreateClient().GetAsync("/api/v1/dashboard")).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Api.CreateClient(TestUser.NoRole()).GetAsync("/api/v1/dashboard")).StatusCode);
    }

    private static Event NewEvent(string title, DateTimeOffset start, bool cancelled = false) => new()
    {
        Title = title,
        StartsAt = start,
        EndsAt = start.AddHours(2),
        Location = Point(40, -75),
        RadiusMiles = 5,
        IsCancelled = cancelled,
        CreatedAt = DateTimeOffset.UtcNow,
        UpdatedAt = DateTimeOffset.UtcNow,
    };
}
