using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;
using Irma.Api.Features.Geocoding;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Irma.Api.Features.Maps;

/// <summary>
/// Fetches base-map tiles from Azure Maps with the API's own Entra identity, so browsers never hold a Maps credential
/// and the web app's content security policy does not need to allow a third-party map host.
/// </summary>
public sealed partial class AzureMapsTileSource(
    HttpClient http,
    TokenCredential credential,
    IOptions<AzureMapsOptions> options,
    ILogger<AzureMapsTileSource> logger) : IMapTileSource
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    public async Task<MapTile?> GetTileAsync(MapTheme theme, int zoom, int x, int y, CancellationToken ct)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ClientId))
        {
            return null;
        }

        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Deadline);

        try
        {
            var token = await credential.GetTokenAsync(new TokenRequestContext([settings.TokenScope]), timeout.Token);

            var uri = QueryHelpers.AddQueryString(
                $"{settings.Endpoint.TrimEnd('/')}/map/tile",
                new Dictionary<string, string?>
                {
                    ["api-version"] = settings.RenderApiVersion,
                    ["tilesetId"] = theme == MapTheme.Dark ? settings.DarkTilesetId : settings.LightTilesetId,
                    ["zoom"] = zoom.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["x"] = x.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["y"] = y.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    ["tileSize"] = "256",
                });

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            request.Headers.Add("x-ms-client-id", settings.ClientId);

            using var response = await http.SendAsync(request, timeout.Token);
            var contentType = response.Content.Headers.ContentType?.MediaType;
            if (!response.IsSuccessStatusCode || contentType is null || !contentType.StartsWith("image/", StringComparison.Ordinal))
            {
                LogUnavailable($"status {(int)response.StatusCode}");
                return null;
            }

            return new MapTile(await response.Content.ReadAsByteArrayAsync(timeout.Token), contentType);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or AuthenticationFailedException)
        {
            LogUnavailable(ex.GetType().Name);
            return null;
        }
    }

    // Tile coordinates reveal which area a user is viewing, so only the outcome category is logged.
    [LoggerMessage(Level = LogLevel.Warning, Message = "Map tile unavailable: {Reason}")]
    private partial void LogUnavailable(string reason);
}
