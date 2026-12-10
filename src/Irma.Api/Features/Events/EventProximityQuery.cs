using Irma.Api.Data;
using Irma.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Features.Events;

/// <summary>Computes which people an event links to. Links are never stored, so they cannot go stale.</summary>
public static class EventProximityQuery
{
    public static async Task<EventDetail> BuildDetail(IrmaDbContext db, Event e, CancellationToken ct)
    {
        var radiusMeters = Geo.MilesToMeters(e.RadiusMiles);
        var origin = e.Location;

        // Distance is computed in the database (geography STDistance, in meters); <= keeps the boundary inside.
        var linked = await db.People.AsNoTracking()
            .Where(p => p.IsActive && p.Location != null && p.Location.Distance(origin) <= radiusMeters)
            .Select(p => new { p.Id, p.DisplayName, p.Status, p.Location, Meters = p.Location!.Distance(origin) })
            .OrderBy(p => p.Meters).ThenBy(p => p.DisplayName)
            .ToListAsync(ct);

        var unknown = await db.People.AsNoTracking()
            .Where(p => p.IsActive && p.Location == null)
            .OrderBy(p => p.DisplayName)
            .Select(p => new UnknownLocationPerson(p.Id, p.DisplayName))
            .ToListAsync(ct);

        var overlapping = e.IsCancelled || linked.Count == 0
            ? []
            : await FindPeopleInOverlappingEvents(db, e, linked.Select(l => l.Id).ToList(), ct);

        return new EventDetail(
            e.Id,
            e.Title,
            e.StartsAt,
            e.EndsAt,
            e.IsCancelled,
            e.Location.ToGeoPoint()!,
            e.LocationLabel,
            e.Address,
            e.RadiusMiles,
            linked.Select(l => new LinkedPerson(
                l.Id, l.DisplayName, l.Status, Geo.MetersToMiles(l.Meters), overlapping.Contains(l.Id), l.Location.ToGeoPoint()!)).ToList(),
            unknown);
    }

    /// <summary>
    /// People (among <paramref name="personIds"/>) who are also linked to another non-cancelled event
    /// that overlaps this one in time. Events that merely touch (end == start) do not overlap.
    /// </summary>
    private static async Task<HashSet<Guid>> FindPeopleInOverlappingEvents(
        IrmaDbContext db, Event e, List<Guid> personIds, CancellationToken ct)
    {
        var others = await db.Events.AsNoTracking()
            .Where(o => o.Id != e.Id && !o.IsCancelled && o.StartsAt < e.EndsAt && o.EndsAt > e.StartsAt)
            .ToListAsync(ct);

        var result = new HashSet<Guid>();
        foreach (var other in others)
        {
            var otherOrigin = other.Location;
            var otherMeters = Geo.MilesToMeters(other.RadiusMiles);
            var ids = await db.People.AsNoTracking()
                .Where(p => personIds.Contains(p.Id) && p.Location != null && p.Location.Distance(otherOrigin) <= otherMeters)
                .Select(p => p.Id)
                .ToListAsync(ct);
            result.UnionWith(ids);
        }

        return result;
    }
}
