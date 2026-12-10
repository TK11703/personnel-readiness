namespace Irma.Api.Features.Maps;

public enum MapTheme
{
    Light,
    Dark,
}

public sealed record MapTile(byte[] Content, string ContentType);

public interface IMapTileSource
{
    /// <summary>Returns null when the tile cannot be provided (maps not configured, service unavailable, no such tile).</summary>
    Task<MapTile?> GetTileAsync(MapTheme theme, int zoom, int x, int y, CancellationToken ct);
}
