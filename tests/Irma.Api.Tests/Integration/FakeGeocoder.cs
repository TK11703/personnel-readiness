using System.Collections.Concurrent;
using System.Globalization;
using System.Text.RegularExpressions;
using Irma.Api.Features;
using Irma.Api.Features.Geocoding;

namespace Irma.Api.Tests.Integration;

/// <summary>
/// Test geocoder: resolves addresses built by <see cref="TestAddress.At"/> to their coordinates and
/// returns anything else as not found, unless a test queues a specific outcome.
/// </summary>
public sealed class FakeGeocoder : IGeocoder
{
    private readonly ConcurrentQueue<GeocodeOutcome> _queued = new();
    private readonly ConcurrentQueue<string> _calls = new();

    public IReadOnlyList<string> Calls => _calls.ToArray();

    /// <summary>The next call returns this outcome instead of the default behaviour.</summary>
    public void Enqueue(GeocodeOutcome outcome) => _queued.Enqueue(outcome);

    public void Reset()
    {
        _queued.Clear();
        _calls.Clear();
    }

    public Task<GeocodeOutcome> GeocodeAsync(string address, CancellationToken ct)
    {
        _calls.Enqueue(address);
        if (_queued.TryDequeue(out var outcome))
        {
            return Task.FromResult(outcome);
        }

        GeocodeOutcome result = TestAddress.TryParse(address, out var point)
            ? new GeocodeOutcome.Success(new AddressMatch($"Resolved: {TestAddress.At(point.Latitude, point.Longitude)}", point, "High"))
            : new GeocodeOutcome.NotFound();
        return Task.FromResult(result);
    }
}

public static partial class TestAddress
{
    /// <summary>An address text the <see cref="FakeGeocoder"/> resolves to the given coordinates.</summary>
    public static string At(double latitude, double longitude) =>
        string.Create(CultureInfo.InvariantCulture, $"geo:{latitude},{longitude}");

    public static bool TryParse(string text, out GeoPoint point)
    {
        var match = Pattern().Match(text);
        if (match.Success)
        {
            point = new GeoPoint(
                double.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture),
                double.Parse(match.Groups[2].Value, CultureInfo.InvariantCulture));
            return true;
        }

        point = default!;
        return false;
    }

    [GeneratedRegex(@"geo:(-?\d+(?:\.\d+)?),(-?\d+(?:\.\d+)?)")]
    private static partial Regex Pattern();
}
