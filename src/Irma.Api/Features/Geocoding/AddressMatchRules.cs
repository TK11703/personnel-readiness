using System.Text.Json;

namespace Irma.Api.Features.Geocoding;

/// <summary>Decides which Azure Maps geocoding results are usable (see specs/002-person-address-geocoding/research.md D4).</summary>
public static class AddressMatchRules
{
    private const int MaxCandidates = 5;

    private sealed record Candidate(AddressMatch Match, bool Ambiguous);

    public static GeocodeOutcome Interpret(string responseBody)
    {
        List<Candidate> usable;
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            usable = ReadCandidates(document.RootElement);
        }
        catch (JsonException)
        {
            return new GeocodeOutcome.NotFound();
        }

        if (usable.Count == 0)
        {
            return new GeocodeOutcome.NotFound();
        }

        var first = usable[0];
        if (first.Match.Confidence == "High" && (usable.Count == 1 || !usable.Any(c => c.Ambiguous)))
        {
            return new GeocodeOutcome.Success(first.Match);
        }

        // Anything short of a clearly best High match, including a lone Medium one (for example a street
        // with no city), goes back to the administrator to confirm.
        return new GeocodeOutcome.Ambiguous(usable.Take(MaxCandidates).Select(c => c.Match).ToList());
    }

    private static List<Candidate> ReadCandidates(JsonElement root)
    {
        var result = new List<Candidate>();
        if (root.ValueKind != JsonValueKind.Object ||
            !root.TryGetProperty("features", out var features) ||
            features.ValueKind != JsonValueKind.Array)
        {
            return result;
        }

        foreach (var feature in features.EnumerateArray())
        {
            if (TryRead(feature) is { } candidate)
            {
                result.Add(candidate);
            }
        }

        return result;
    }

    private static Candidate? TryRead(JsonElement feature)
    {
        if (!feature.TryGetProperty("properties", out var properties) || properties.ValueKind != JsonValueKind.Object ||
            !feature.TryGetProperty("geometry", out var geometry) || geometry.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        // Street-level matches only: anything else would place a person at a city or postal-code centre.
        if (Text(properties, "type") != "Address")
        {
            return null;
        }

        var codes = new List<string>();
        if (properties.TryGetProperty("matchCodes", out var matchCodes) && matchCodes.ValueKind == JsonValueKind.Array)
        {
            codes.AddRange(matchCodes.EnumerateArray().Select(c => c.GetString() ?? string.Empty));
        }

        if (codes.Contains("UpHierarchy"))
        {
            return null;
        }

        // Azure Maps returns Low confidence guesses for nonsense input (a made-up house number matched to another city).
        var confidence = Text(properties, "confidence") ?? "Low";
        if (confidence == "Low")
        {
            return null;
        }

        if (!properties.TryGetProperty("address", out var address) || address.ValueKind != JsonValueKind.Object ||
            Text(address, "formattedAddress") is not { Length: > 0 } formatted)
        {
            return null;
        }

        if (!geometry.TryGetProperty("coordinates", out var coordinates) ||
            coordinates.ValueKind != JsonValueKind.Array || coordinates.GetArrayLength() < 2 ||
            coordinates[0].ValueKind != JsonValueKind.Number || coordinates[1].ValueKind != JsonValueKind.Number)
        {
            return null;
        }

        // GeoJSON positions are longitude first.
        var longitude = coordinates[0].GetDouble();
        var latitude = coordinates[1].GetDouble();
        if (latitude is < -90 or > 90 || longitude is < -180 or > 180)
        {
            return null;
        }

        var match = new AddressMatch(formatted, new GeoPoint(latitude, longitude), confidence);
        return new Candidate(match, codes.Contains("Ambiguous"));
    }

    private static string? Text(JsonElement element, string name) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;
}
