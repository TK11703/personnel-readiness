using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Irma.Api.Tests.Integration;

public static class EventHelpers
{
    public static readonly DateTimeOffset Start = new(2030, 6, 1, 9, 0, 0, TimeSpan.Zero);

    /// <summary>Event at 40.0, -75.0 by default; 0.05 degrees of latitude is about 3.45 miles.</summary>
    public static async Task<JsonElement> CreateEventAsync(
        this HttpClient admin,
        string title = "Field exercise",
        DateTimeOffset? start = null,
        DateTimeOffset? end = null,
        double latitude = 40.0,
        double longitude = -75.0,
        decimal radiusMiles = 5m,
        string? label = null,
        string? address = null)
    {
        var begin = start ?? Start;
        var response = await admin.PostAsJsonAsync("/api/v1/events", new
        {
            title,
            startsAt = begin,
            endsAt = end ?? begin.AddHours(8),
            location = new { latitude, longitude },
            locationLabel = label,
            address,
            radiusMiles,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> GetEventAsync(this HttpClient client, Guid id)
    {
        var response = await client.GetAsync($"/api/v1/events/{id}");
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static IEnumerable<string?> LinkedNames(this JsonElement detail) =>
        detail.GetProperty("linkedPersonnel").EnumerateArray().Select(p => p.GetProperty("displayName").GetString());

    public static IEnumerable<string?> UnknownNames(this JsonElement detail) =>
        detail.GetProperty("locationUnknownPersonnel").EnumerateArray().Select(p => p.GetProperty("displayName").GetString());
}
