namespace Irma.Api.Features.Geocoding;

/// <summary>One standardized address returned by the geocoding service.</summary>
public sealed record AddressMatch(string FormattedAddress, GeoPoint Location, string Confidence);

/// <summary>Result of geocoding one address.</summary>
public abstract record GeocodeOutcome
{
    private GeocodeOutcome()
    {
    }

    /// <summary>Exactly one usable street-level match.</summary>
    public sealed record Success(AddressMatch Match) : GeocodeOutcome;

    /// <summary>Several plausible matches (at most five); the administrator must choose.</summary>
    public sealed record Ambiguous(IReadOnlyList<AddressMatch> Candidates) : GeocodeOutcome;

    /// <summary>No usable street-level match.</summary>
    public sealed record NotFound : GeocodeOutcome;

    /// <summary>The service could not be reached or refused the request; nothing is known about the address.</summary>
    public sealed record Unavailable : GeocodeOutcome;
}
