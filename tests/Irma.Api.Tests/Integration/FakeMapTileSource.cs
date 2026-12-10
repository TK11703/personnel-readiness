using Irma.Api.Features.Maps;

namespace Irma.Api.Tests.Integration;

/// <summary>Stands in for Azure Maps tiles: serves a tiny PNG unless a test marks the service unavailable.</summary>
public sealed class FakeMapTileSource : IMapTileSource
{
    private static readonly byte[] Png =
        Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNkYAAAAAYAAjCB0C8AAAAASUVORK5CYII=");

    public bool Unavailable { get; set; }

    public (MapTheme Theme, int Zoom, int X, int Y)? LastRequest { get; private set; }

    public void Reset()
    {
        Unavailable = false;
        LastRequest = null;
    }

    public Task<MapTile?> GetTileAsync(MapTheme theme, int zoom, int x, int y, CancellationToken ct)
    {
        LastRequest = (theme, zoom, x, y);
        return Task.FromResult<MapTile?>(Unavailable ? null : new MapTile(Png, "image/png"));
    }
}
