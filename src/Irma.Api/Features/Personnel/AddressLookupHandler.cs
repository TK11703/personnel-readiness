using Irma.Api.Features.Geocoding;
using Microsoft.AspNetCore.Http.HttpResults;

namespace Irma.Api.Features.Personnel;

public static class AddressLookupHandler
{
    /// <summary>Previews the matches for an address. Nothing is saved and nothing from the result is trusted on save.</summary>
    public static async Task<Results<Ok<AddressLookupResult>, ProblemHttpResult>> Lookup(
        AddressLookupRequest request, IGeocoder geocoder, CancellationToken ct)
    {
        var outcome = await geocoder.GeocodeAsync(AddressText.Normalize(request.Address), ct);

        if (outcome is GeocodeOutcome.Success success)
        {
            return TypedResults.Ok(new AddressLookupResult([success.Match]));
        }

        if (outcome is GeocodeOutcome.Ambiguous ambiguous)
        {
            return TypedResults.Ok(new AddressLookupResult(ambiguous.Candidates));
        }

        return AddressProblems.ToResult(outcome);
    }
}
