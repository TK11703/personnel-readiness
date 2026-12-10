using Irma.Api.Domain;

namespace Irma.Api.Features.Events;

public sealed record EventSummary(Guid Id, string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt, bool IsCancelled);

public sealed record EventInput(
    string Title,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    GeoPoint? Location,
    string? LocationLabel,
    decimal RadiusMiles,
    string? Address = null);

public sealed record LinkedPerson(
    Guid PersonId,
    string DisplayName,
    ReadinessStatus Status,
    double DistanceMiles,
    bool OverlapsOtherEvent,
    GeoPoint Location);

public sealed record UnknownLocationPerson(Guid PersonId, string DisplayName);

public sealed record EventDetail(
    Guid Id,
    string Title,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    bool IsCancelled,
    GeoPoint Location,
    string? LocationLabel,
    string? Address,
    decimal RadiusMiles,
    IReadOnlyList<LinkedPerson> LinkedPersonnel,
    IReadOnlyList<UnknownLocationPerson> LocationUnknownPersonnel);
