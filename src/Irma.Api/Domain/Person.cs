using NetTopologySuite.Geometries;

namespace Irma.Api.Domain;

public class Person
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Entra object ID of the matching sign-in; unique when present.</summary>
    public Guid? EntraObjectId { get; set; }

    /// <summary>Required, at most 200 characters.</summary>
    public required string DisplayName { get; set; }

    /// <summary>Required, unique, at most 320 characters.</summary>
    public required string Email { get; set; }

    /// <summary>Required; defaults to Green. Never changes automatically.</summary>
    public ReadinessStatus Status { get; set; } = ReadinessStatus.Green;

    /// <summary>geography point (SRID 4326); null means "location unknown". Derived from <see cref="Address"/> by the API, never set from a client.</summary>
    public Point? Location { get; set; }

    /// <summary>Standardized address from the last successful lookup, at most 500 characters. Null for legacy or cleared addresses.</summary>
    public string? Address { get; set; }

    /// <summary>When <see cref="Location"/> was derived from <see cref="Address"/>; null if and only if <see cref="Address"/> is null.</summary>
    public DateTimeOffset? LocationResolvedAt { get; set; }

    public bool IsActive { get; set; } = true;

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset UpdatedAt { get; set; }
}
