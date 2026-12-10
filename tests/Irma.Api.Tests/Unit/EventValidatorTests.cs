using FluentValidation.TestHelper;
using Irma.Api.Features;
using Irma.Api.Features.Events;

namespace Irma.Api.Tests.Unit;

public class EventValidatorTests
{
    private static readonly DateTimeOffset Start = new(2030, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private readonly EventInputValidator _validator = new();

    private static EventInput Valid() => new("Exercise", Start, Start.AddHours(2), new GeoPoint(40, -75), null, 5m);

    [Fact]
    public void Valid_event_passes() => _validator.TestValidate(Valid()).ShouldNotHaveAnyValidationErrors();

    [Fact]
    public void Title_is_required_and_at_most_200_characters()
    {
        _validator.TestValidate(Valid() with { Title = "" }).ShouldHaveValidationErrorFor(e => e.Title);
        _validator.TestValidate(Valid() with { Title = new string('t', 201) }).ShouldHaveValidationErrorFor(e => e.Title);
        _validator.TestValidate(Valid() with { Title = new string('t', 200) }).ShouldNotHaveValidationErrorFor(e => e.Title);
    }

    [Fact]
    public void LocationLabel_is_at_most_200_characters()
    {
        _validator.TestValidate(Valid() with { LocationLabel = new string('l', 201) }).ShouldHaveValidationErrorFor(e => e.LocationLabel);
        _validator.TestValidate(Valid() with { LocationLabel = new string('l', 200) }).ShouldNotHaveValidationErrorFor(e => e.LocationLabel);
    }

    [Fact]
    public void End_must_be_after_start()
    {
        _validator.TestValidate(Valid() with { EndsAt = Start }).ShouldHaveValidationErrorFor(e => e.EndsAt);
        _validator.TestValidate(Valid() with { EndsAt = Start.AddMinutes(-1) }).ShouldHaveValidationErrorFor(e => e.EndsAt);
        _validator.TestValidate(Valid() with { EndsAt = Start.AddMinutes(1) }).ShouldNotHaveValidationErrorFor(e => e.EndsAt);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Radius_must_be_greater_than_zero(double radius)
    {
        _validator.TestValidate(Valid() with { RadiusMiles = (decimal)radius }).ShouldHaveValidationErrorFor(e => e.RadiusMiles);
    }

    [Fact]
    public void Address_is_optional_and_at_most_500_characters()
    {
        _validator.TestValidate(Valid() with { Address = null }).ShouldNotHaveValidationErrorFor(e => e.Address);
        _validator.TestValidate(Valid() with { Address = "" }).ShouldNotHaveValidationErrorFor(e => e.Address);
        _validator.TestValidate(Valid() with { Address = "   " }).ShouldNotHaveValidationErrorFor(e => e.Address);
        _validator.TestValidate(Valid() with { Address = new string('a', 500) }).ShouldNotHaveValidationErrorFor(e => e.Address);
        _validator.TestValidate(Valid() with { Address = new string('a', 501) }).ShouldHaveValidationErrorFor(e => e.Address);
    }

    [Theory]
    [InlineData("1 Main St\u0000")]
    [InlineData("1 Main St\u0007")]
    [InlineData("1 Main St\u007f")]
    public void Address_must_not_contain_control_characters(string address)
    {
        _validator.TestValidate(Valid() with { Address = address }).ShouldHaveValidationErrorFor(e => e.Address);
    }

    [Fact]
    public void Address_may_contain_line_breaks_and_tabs()
    {
        _validator.TestValidate(Valid() with { Address = "1 Main St\r\nTown\tST" }).ShouldNotHaveValidationErrorFor(e => e.Address);
    }

    [Fact]
    public void Location_is_required_and_range_checked()
    {
        _validator.TestValidate(Valid() with { Location = null }).ShouldHaveValidationErrorFor(e => e.Location);
        Assert.False(_validator.TestValidate(Valid() with { Location = new GeoPoint(91, 0) }).IsValid);
        Assert.False(_validator.TestValidate(Valid() with { Location = new GeoPoint(0, 181) }).IsValid);
        Assert.True(_validator.TestValidate(Valid() with { Location = new GeoPoint(-90, -180) }).IsValid);
    }
}
