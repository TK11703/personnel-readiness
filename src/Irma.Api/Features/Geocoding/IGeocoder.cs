namespace Irma.Api.Features.Geocoding;

public interface IGeocoder
{
    Task<GeocodeOutcome> GeocodeAsync(string address, CancellationToken ct);
}
