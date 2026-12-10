using System.ComponentModel.DataAnnotations;
using Irma.Api.Features.Freshness;

namespace Irma.Api.Tests.Unit;

public class StatusFreshnessOptionsTests
{
    private static bool IsValid(StatusFreshnessOptions options) =>
        Validator.TryValidateObject(options, new ValidationContext(options), null, validateAllProperties: true);

    [Fact]
    public void Default_threshold_is_three_months()
    {
        Assert.Equal(3, new StatusFreshnessOptions().StaleAfterMonths);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(3)]
    [InlineData(120)]
    public void Whole_months_from_1_to_120_are_valid(int months)
    {
        Assert.True(IsValid(new StatusFreshnessOptions { StaleAfterMonths = months }));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    [InlineData(121)]
    public void Values_outside_1_to_120_are_invalid(int months)
    {
        Assert.False(IsValid(new StatusFreshnessOptions { StaleAfterMonths = months }));
    }
}
