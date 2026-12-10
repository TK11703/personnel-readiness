using Irma.Api.Domain;
using Irma.Api.Features.Geocoding;

namespace Irma.Api.Features.Personnel;

/// <summary>
/// Coordinates are never accepted from clients: <see cref="Address"/> is geocoded by the API.
/// A null address leaves the stored address as it is; an empty one clears it.
/// </summary>
public sealed record PersonInput(string DisplayName, string Email, ReadinessStatus? Status, string? Address);

public sealed record PersonDto(
    Guid Id,
    string DisplayName,
    string Email,
    ReadinessStatus Status,
    string? Address,
    GeoPoint? Location,
    DateTimeOffset? LocationResolvedAt,
    bool IsActive,
    DateTimeOffset UpdatedAt)
{
    public static PersonDto From(Person person) => new(
        person.Id,
        person.DisplayName,
        person.Email,
        person.Status,
        person.Address,
        person.Location.ToGeoPoint(),
        person.LocationResolvedAt,
        person.IsActive,
        person.UpdatedAt);
}

public sealed record AddressLookupRequest(string Address);

public sealed record AddressLookupResult(IReadOnlyList<AddressMatch> Matches);

public sealed record PersonnelPage(IReadOnlyList<PersonDto> Items, int Total, int Page, int PageSize);

public sealed record StatusChangeInput(ReadinessStatus? Status, string? Note);

public sealed record StatusChangeDto(
    Guid Id,
    Guid PersonId,
    ReadinessStatus? PreviousStatus,
    ReadinessStatus NewStatus,
    string? Note,
    string ChangedByName,
    DateTimeOffset ChangedAt)
{
    public static StatusChangeDto From(StatusChange change) => new(
        change.Id,
        change.PersonId,
        change.PreviousStatus,
        change.NewStatus,
        change.Note,
        change.ChangedByName,
        change.ChangedAt);
}
