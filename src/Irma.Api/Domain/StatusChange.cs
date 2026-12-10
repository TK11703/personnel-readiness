namespace Irma.Api.Domain;

/// <summary>Append-only record of a readiness status change.</summary>
public class StatusChange
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid PersonId { get; set; }

    /// <summary>Null for the initial value recorded when a person is added.</summary>
    public ReadinessStatus? PreviousStatus { get; set; }

    public ReadinessStatus NewStatus { get; set; }

    /// <summary>Optional, at most 1000 characters.</summary>
    public string? Note { get; set; }

    public Guid ChangedByObjectId { get; set; }

    /// <summary>At most 200 characters; the display name at the time of the change.</summary>
    public required string ChangedByName { get; set; }

    public DateTimeOffset ChangedAt { get; set; }
}
