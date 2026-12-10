namespace Irma.Api.Features.Geocoding;

/// <summary>Azure Maps settings (section "AzureMaps"). Authentication is Microsoft Entra only; there is no key.</summary>
public sealed class AzureMapsOptions
{
    public const string SectionName = "AzureMaps";

    public string Endpoint { get; set; } = "https://atlas.microsoft.com";

    public string TokenScope { get; set; } = "https://atlas.microsoft.com/.default";

    public string ApiVersion { get; set; } = "2025-01-01";

    /// <summary>Render (map tile) API version.</summary>
    public string RenderApiVersion { get; set; } = "2024-04-01";

    public string LightTilesetId { get; set; } = "microsoft.base.road";

    public string DarkTilesetId { get; set; } = "microsoft.base.darkgrey";

    /// <summary>The Maps account's unique ID, sent as x-ms-client-id. Empty disables geocoding.</summary>
    public string ClientId { get; set; } = string.Empty;
}
