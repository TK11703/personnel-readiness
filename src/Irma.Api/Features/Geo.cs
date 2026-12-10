using NetTopologySuite.Geometries;

namespace Irma.Api.Features;

/// <summary>A WGS84 latitude/longitude pair as exposed by the API.</summary>
public sealed record GeoPoint(double Latitude, double Longitude);

public static class Geo
{
    private const double MetersPerMile = 1609.344;

    public static double MilesToMeters(decimal miles) => (double)miles * MetersPerMile;

    public static double MetersToMiles(double meters) => meters / MetersPerMile;
}

public static class GeoExtensions
{
    private const int Wgs84 = 4326;

    /// <summary>geography points are (longitude, latitude), i.e. X is longitude.</summary>
    public static Point ToPoint(this GeoPoint point) => new(point.Longitude, point.Latitude) { SRID = Wgs84 };

    public static GeoPoint? ToGeoPoint(this Point? point) => point is null ? null : new GeoPoint(point.Y, point.X);
}
