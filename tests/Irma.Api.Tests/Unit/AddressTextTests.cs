using Irma.Api.Features.Geocoding;

namespace Irma.Api.Tests.Unit;

public class AddressTextTests
{
    [Theory]
    [InlineData("  1 Main St  ", "1 Main St")]
    [InlineData("1   Main \t St\n", "1 Main St")]
    [InlineData("", "")]
    [InlineData("   ", "")]
    [InlineData(null, "")]
    public void Normalize_trims_and_collapses_whitespace(string? input, string expected)
    {
        Assert.Equal(expected, AddressText.Normalize(input));
    }

    [Theory]
    [InlineData("1 Main St", "1 main   st", true)]
    [InlineData("1 Main St", " 1 MAIN ST ", true)]
    [InlineData("1 Main St", "2 Main St", false)]
    [InlineData(null, "", true)]
    [InlineData(null, "1 Main St", false)]
    public void Same_ignores_case_and_whitespace(string? a, string? b, bool expected)
    {
        Assert.Equal(expected, AddressText.Same(a, b));
    }
}
