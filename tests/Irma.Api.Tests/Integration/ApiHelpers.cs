using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace Irma.Api.Tests.Integration;

/// <summary>Small helpers so tests read as scenarios.</summary>
public static class ApiHelpers
{
    public static async Task<JsonElement> CreatePersonAsync(
        this HttpClient admin,
        string name,
        string email,
        string? status = null,
        string? address = null)
    {
        var response = await admin.PostAsJsonAsync("/api/v1/personnel", new
        {
            displayName = name,
            email,
            status,
            address,
        });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static async Task<JsonElement> ChangeStatusAsync(
        this HttpClient client, Guid personId, string status, string? note = null)
    {
        var response = await client.PutAsJsonAsync($"/api/v1/personnel/{personId}/status", new { status, note });
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public static Guid GetId(this JsonElement element) => element.GetProperty("id").GetGuid();

    public static string Status(this JsonElement element) => element.GetProperty("status").GetString()!;
}
