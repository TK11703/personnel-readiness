using Irma.Api.Features.Maps;
using Irma.Api.Security;

namespace Irma.Api.Endpoints;

public static class MapEndpoints
{
    private const int MaxZoom = 19;

    public static RouteGroupBuilder MapMaps(this RouteGroupBuilder group)
    {
        group.MapGet("/maps/tiles/{zoom}/{x}/{y}", Tile)
            .WithName("getMapTile")
            .RequireAuthorization(Policies.UserOrAdministrator);

        return group;
    }

    // The route values are parsed here (not constrained in the route) so unauthenticated callers always get 401, not 404.
    private static async Task<IResult> Tile(
        string zoom, string x, string y, string? theme, HttpContext http, IMapTileSource tiles, CancellationToken ct)
    {
        if (!int.TryParse(zoom, out var z) || z is < 0 or > MaxZoom
            || !int.TryParse(x, out var tx) || !int.TryParse(y, out var ty))
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid tile coordinates.");
        }

        var span = 1 << z;
        if (tx < 0 || tx >= span || ty < 0 || ty >= span)
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid tile coordinates.");
        }

        MapTheme mapTheme;
        if (string.IsNullOrEmpty(theme) || theme.Equals("light", StringComparison.OrdinalIgnoreCase))
        {
            mapTheme = MapTheme.Light;
        }
        else if (theme.Equals("dark", StringComparison.OrdinalIgnoreCase))
        {
            mapTheme = MapTheme.Dark;
        }
        else
        {
            return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Unknown map theme.");
        }

        var tile = await tiles.GetTileAsync(mapTheme, z, tx, ty, ct);
        if (tile is null)
        {
            return Results.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Map tiles are unavailable.");
        }

        // Base-map imagery carries no personal data, so browsers may keep it.
        http.Response.Headers.CacheControl = "private, max-age=86400";
        return Results.Bytes(tile.Content, tile.ContentType);
    }
}
