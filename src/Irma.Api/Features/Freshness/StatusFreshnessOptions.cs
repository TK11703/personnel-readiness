using System.ComponentModel.DataAnnotations;

namespace Irma.Api.Features.Freshness;

/// <summary>How long a status may go without an update before the person needs attention (section "StatusFreshness").</summary>
public sealed class StatusFreshnessOptions
{
    public const string SectionName = "StatusFreshness";

    [Range(1, 120)]
    public int StaleAfterMonths { get; set; } = 3;

    /// <summary>People whose last status update is earlier than this are stale.</summary>
    public DateTimeOffset CutoffFor(DateTimeOffset now) => now.AddMonths(-StaleAfterMonths);
}
