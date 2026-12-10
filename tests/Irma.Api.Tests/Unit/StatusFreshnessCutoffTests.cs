using Irma.Api.Features.Freshness;

namespace Irma.Api.Tests.Unit;

public class StatusFreshnessCutoffTests
{
    [Fact]
    public void Three_months_back_from_the_same_day_and_time()
    {
        var options = new StatusFreshnessOptions { StaleAfterMonths = 3 };

        var cutoff = options.CutoffFor(DateTimeOffset.Parse("2026-12-10T12:00:00Z"));

        Assert.Equal(DateTimeOffset.Parse("2026-09-10T12:00:00Z"), cutoff);
    }

    [Fact]
    public void A_month_end_clamps_to_the_last_day_of_a_shorter_month()
    {
        var three = new StatusFreshnessOptions { StaleAfterMonths = 3 };
        var one = new StatusFreshnessOptions { StaleAfterMonths = 1 };

        Assert.Equal(DateTimeOffset.Parse("2026-02-28T00:00:00Z"), three.CutoffFor(DateTimeOffset.Parse("2026-05-31T00:00:00Z")));
        Assert.Equal(DateTimeOffset.Parse("2026-02-28T00:00:00Z"), one.CutoffFor(DateTimeOffset.Parse("2026-03-31T00:00:00Z")));
    }

    [Fact]
    public void The_offset_of_the_input_is_preserved()
    {
        var options = new StatusFreshnessOptions { StaleAfterMonths = 3 };

        var cutoff = options.CutoffFor(DateTimeOffset.Parse("2026-12-10T12:00:00-05:00"));

        Assert.Equal(TimeSpan.FromHours(-5), cutoff.Offset);
    }
}
