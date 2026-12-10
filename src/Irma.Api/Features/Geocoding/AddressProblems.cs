using Microsoft.AspNetCore.Http.HttpResults;

namespace Irma.Api.Features.Geocoding;

/// <summary>Maps a geocoding outcome that cannot be saved to an RFC 9457 problem response with a machine-readable code.</summary>
public static class AddressProblems
{
    public static ProblemHttpResult ToResult(GeocodeOutcome outcome) => outcome switch
    {
        GeocodeOutcome.Unavailable => TypedResults.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "Address lookup is unavailable",
            detail: "The address could not be checked right now. Nothing was saved; try again later.",
            extensions: Code("geocoding_unavailable")),
        GeocodeOutcome.Ambiguous ambiguous => TypedResults.Problem(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            title: "Address is ambiguous",
            detail: "More than one address matches. Choose the correct one and save again. Nothing was saved.",
            extensions: new Dictionary<string, object?>
            {
                ["code"] = "address_ambiguous",
                ["candidates"] = ambiguous.Candidates,
            }),
        _ => TypedResults.Problem(
            statusCode: StatusCodes.Status422UnprocessableEntity,
            title: "Address not found",
            detail: "The address could not be located. Check it and try again. Nothing was saved.",
            extensions: Code("address_not_found")),
    };

    private static Dictionary<string, object?> Code(string code) => new() { ["code"] = code };
}
