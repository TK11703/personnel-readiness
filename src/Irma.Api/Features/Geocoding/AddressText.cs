using System.Text.RegularExpressions;

namespace Irma.Api.Features.Geocoding;

public static partial class AddressText
{
    /// <summary>Trims and collapses internal whitespace; null becomes empty.</summary>
    public static string Normalize(string? address) =>
        string.IsNullOrWhiteSpace(address) ? string.Empty : Whitespace().Replace(address.Trim(), " ");

    /// <summary>True when two addresses differ only in case or whitespace.</summary>
    public static bool Same(string? a, string? b) =>
        string.Equals(Normalize(a), Normalize(b), StringComparison.OrdinalIgnoreCase);

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
