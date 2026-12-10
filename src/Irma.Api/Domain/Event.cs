using NetTopologySuite.Geometries;

namespace Irma.Api.Domain;

public class Event
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Required, at most 200 characters.</summary>
    public required string Title { get; set; }

    public DateTimeOffset StartsAt { get; set; }

    /// <summary>Must be after <see cref="StartsAt"/>.</summary>
    public DateTimeOffset EndsAt { get; set; }

    /// <summary>geography point (SRID 4326); required.</summary>
    public required Point Location { get; set; }

    /// <summary>Optional free-text place name, at most 200 characters.</summary>
    public string? LocationLabel { get; set; }

    /// <summary>Validated address saved with the event, at most 500 characters; informational, never used for linking.</summary>
    public string? Address { get; set; }

    /// <summary>decimal(8,2); must be greater than 0.</summary>
    public decimal RadiusMiles { get; set; }

    public bool IsCancelled { get; set; }

    public Guid CreatedByObjectId { get; set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
