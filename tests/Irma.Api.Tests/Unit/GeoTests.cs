using Irma.Api.Features;

namespace Irma.Api.Tests.Unit;

public class GeoTests
{
    [Fact]
    public void Miles_convert_to_meters_using_1609_344()
    {
        Assert.Equal(1609.344, Geo.MilesToMeters(1m), 6);
        Assert.Equal(16093.44, Geo.MilesToMeters(10m), 6);
        Assert.Equal(804.672, Geo.MilesToMeters(0.5m), 6);
    }

    [Fact]
    public void Meters_convert_back_to_miles()
    {
        Assert.Equal(1.0, Geo.MetersToMiles(1609.344), 9);
    }

    [Fact]
    public void Points_are_longitude_first_with_the_WGS84_SRID()
    {
        var point = new GeoPoint(Latitude: 40.5, Longitude: -75.25).ToPoint();

        Assert.Equal(-75.25, point.X);
        Assert.Equal(40.5, point.Y);
        Assert.Equal(4326, point.SRID);
        Assert.Equal(new GeoPoint(40.5, -75.25), point.ToGeoPoint());
    }
}
