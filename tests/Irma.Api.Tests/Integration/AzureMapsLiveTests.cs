using Azure.Identity;
using Irma.Api.Features.Geocoding;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Irma.Api.Tests.Integration;

/// <summary>Runs only when AzureMaps__ClientId is set (and you are signed in, for example with `az login`).</summary>
public sealed class LiveFactAttribute : FactAttribute
{
    public LiveFactAttribute()
    {
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("AzureMaps__ClientId")))
        {
            Skip = "Set AzureMaps__ClientId to run the live Azure Maps check.";
        }
    }
}

/// <summary>One smoke test against the real service to confirm the response shape the rules rely on.</summary>
public sealed class AzureMapsLiveTests
{
    // Only outcome categories are logged by the geocoder, so surfacing them in a failure message is safe.
    private sealed class ListLogger : ILogger<AzureMapsGeocoder>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter) =>
            Messages.Add(formatter(state, exception));
    }

    private readonly ListLogger _logger = new();

    private AzureMapsGeocoder Create()
    {
        var options = new AzureMapsOptions { ClientId = Environment.GetEnvironmentVariable("AzureMaps__ClientId")! };
        if (Environment.GetEnvironmentVariable("AzureMaps__Endpoint") is { Length: > 0 } endpoint)
        {
            options.Endpoint = endpoint;
        }

        if (Environment.GetEnvironmentVariable("AzureMaps__TokenScope") is { Length: > 0 } scope)
        {
            options.TokenScope = scope;
        }

        return new AzureMapsGeocoder(
            new HttpClient(), new DefaultAzureCredential(), Options.Create(options), _logger);
    }

    [LiveFact]
    public async Task A_known_street_address_resolves_near_its_real_location()
    {
        var outcome = await Create().GeocodeAsync("15127 NE 24th St, Redmond, WA 98052", CancellationToken.None);

        Assert.True(outcome is GeocodeOutcome.Success, $"{outcome.GetType().Name}: {string.Join(" | ", _logger.Messages)}");
        var success = (GeocodeOutcome.Success)outcome;
        Assert.InRange(success.Match.Location.Latitude, 47.60, 47.66);
        Assert.InRange(success.Match.Location.Longitude, -122.17, -122.10);
        Assert.Contains("Redmond", success.Match.FormattedAddress);
    }

    [LiveFact]
    public async Task A_nonsense_address_is_not_located()
    {
        var outcome = await Create().GeocodeAsync("zzzz qqqq 000000 nowhere", CancellationToken.None);

        Assert.True(outcome is GeocodeOutcome.NotFound or GeocodeOutcome.Ambiguous, $"{outcome.GetType().Name}: {string.Join(" | ", _logger.Messages)}");
    }
}
