using Irma.Api.Features;
using Irma.Api.Features.Geocoding;

namespace Irma.Api.Tests.Unit;

public class AddressMatchRulesTests
{
    private static string Fixture(string name) =>
        File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Unit", "Fixtures", "AzureMaps", name));

    private static string Feature(string text, string type, string confidence, string[] codes, double lon = -75, double lat = 40)
    {
        var matchCodes = string.Join(",", codes.Select(c => $"\"{c}\""));
        var coordinates = string.Create(System.Globalization.CultureInfo.InvariantCulture, $"[{lon},{lat}]");
        return "{\"type\":\"Feature\",\"properties\":{\"address\":{\"formattedAddress\":\"" + text + "\"},\"type\":\"" + type +
            "\",\"confidence\":\"" + confidence + "\",\"matchCodes\":[" + matchCodes + "]},\"geometry\":{\"type\":\"Point\",\"coordinates\":" +
            coordinates + "}}";
    }

    private static string Collection(params string[] features) =>
        "{\"type\":\"FeatureCollection\",\"features\":[" + string.Join(",", features) + "]}";

    [Fact]
    public void A_single_clear_address_is_a_success_with_longitude_first_coordinates()
    {
        var outcome = AddressMatchRules.Interpret(Fixture("single-address.json"));

        var success = Assert.IsType<GeocodeOutcome.Success>(outcome);
        Assert.Equal("15127 NE 24th St, Redmond, WA 98052", success.Match.FormattedAddress);
        Assert.Equal(47.630358, success.Match.Location.Latitude, 6);
        Assert.Equal(-122.138681, success.Match.Location.Longitude, 6);
        Assert.Equal("High", success.Match.Confidence);
    }

    [Fact]
    public void Several_ambiguous_addresses_are_returned_as_candidates()
    {
        var outcome = AddressMatchRules.Interpret(Fixture("ambiguous.json"));

        var ambiguous = Assert.IsType<GeocodeOutcome.Ambiguous>(outcome);
        Assert.Equal(
            ["128 N Main St, Springfield, IL 62701", "128 S Main St, Springfield, IL 62701"],
            ambiguous.Candidates.Select(c => c.FormattedAddress));
    }

    [Fact]
    public void Matches_that_moved_up_the_hierarchy_are_not_usable()
    {
        Assert.IsType<GeocodeOutcome.NotFound>(AddressMatchRules.Interpret(Fixture("up-hierarchy-only.json")));
    }

    [Theory]
    [InlineData("empty.json")]
    [InlineData("malformed.json")]
    public void Empty_or_malformed_responses_are_not_found(string fixture)
    {
        Assert.IsType<GeocodeOutcome.NotFound>(AddressMatchRules.Interpret(Fixture(fixture)));
    }

    [Fact]
    public void Non_address_results_are_ignored()
    {
        var json = Collection(
            Feature("Springfield, IL", "PopulatedPlace", "High", ["Good"]),
            Feature("1 Main St, Springfield, IL", "Address", "High", ["Good"]));

        var success = Assert.IsType<GeocodeOutcome.Success>(AddressMatchRules.Interpret(json));
        Assert.Equal("1 Main St, Springfield, IL", success.Match.FormattedAddress);
    }

    [Fact]
    public void A_lone_high_confidence_result_is_accepted_even_when_marked_ambiguous()
    {
        var json = Collection(Feature("1 Main St", "Address", "High", ["Ambiguous"]));

        Assert.IsType<GeocodeOutcome.Success>(AddressMatchRules.Interpret(json));
    }

    [Fact]
    public void A_lone_medium_confidence_result_must_be_confirmed()
    {
        // Real behaviour: "128 Main St" with no city comes back as one Medium match in another state.
        var json = Collection(Feature("128 Main St, Oneonta, NY 13820", "Address", "Medium", ["Good"]));

        var ambiguous = Assert.IsType<GeocodeOutcome.Ambiguous>(AddressMatchRules.Interpret(json));
        Assert.Equal(["128 Main St, Oneonta, NY 13820"], ambiguous.Candidates.Select(c => c.FormattedAddress));
    }

    [Fact]
    public void Low_confidence_results_are_ignored()
    {
        // Real behaviour: a made-up house number is matched to a different street in another city.
        var json = Collection(Feature("99999 SW 74th St, Oklahoma City, OK 73169", "Address", "Low", ["Good"]));

        Assert.IsType<GeocodeOutcome.NotFound>(AddressMatchRules.Interpret(json));
    }

    [Fact]
    public void A_low_confidence_result_does_not_make_a_high_one_ambiguous_or_win_over_it()
    {
        var json = Collection(
            Feature("1 Main St, A", "Address", "Low", ["Ambiguous"]),
            Feature("1 Main St, B", "Address", "High", ["Good"]));

        var success = Assert.IsType<GeocodeOutcome.Success>(AddressMatchRules.Interpret(json));
        Assert.Equal("1 Main St, B", success.Match.FormattedAddress);
    }

    [Fact]
    public void A_high_confidence_first_result_wins_when_nothing_is_ambiguous()
    {
        var json = Collection(
            Feature("1 Main St, A", "Address", "High", ["Good"]),
            Feature("1 Main St, B", "Address", "Medium", ["Good"]));

        var success = Assert.IsType<GeocodeOutcome.Success>(AddressMatchRules.Interpret(json));
        Assert.Equal("1 Main St, A", success.Match.FormattedAddress);
    }

    [Fact]
    public void A_high_confidence_first_result_is_not_enough_when_any_result_is_ambiguous()
    {
        var json = Collection(
            Feature("1 Main St, A", "Address", "High", ["Good"]),
            Feature("1 Main St, B", "Address", "High", ["Ambiguous"]));

        Assert.IsType<GeocodeOutcome.Ambiguous>(AddressMatchRules.Interpret(json));
    }

    [Fact]
    public void Candidates_are_capped_at_five()
    {
        var json = Collection(Enumerable.Range(1, 8)
            .Select(i => Feature($"{i} Main St", "Address", "Medium", ["Ambiguous"]))
            .ToArray());

        var ambiguous = Assert.IsType<GeocodeOutcome.Ambiguous>(AddressMatchRules.Interpret(json));
        Assert.Equal(5, ambiguous.Candidates.Count);
    }

    [Theory]
    [InlineData(-75, 90.5)]
    [InlineData(-75, -90.5)]
    [InlineData(180.5, 40)]
    [InlineData(-180.5, 40)]
    public void Out_of_range_coordinates_are_rejected(double longitude, double latitude)
    {
        var json = Collection(Feature("1 Main St", "Address", "High", ["Good"], longitude, latitude));

        Assert.IsType<GeocodeOutcome.NotFound>(AddressMatchRules.Interpret(json));
    }

    [Fact]
    public void Features_without_a_formatted_address_are_ignored()
    {
        var json = Collection(Feature("", "Address", "High", ["Good"]));

        Assert.IsType<GeocodeOutcome.NotFound>(AddressMatchRules.Interpret(json));
    }
}
