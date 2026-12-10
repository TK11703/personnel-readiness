using Irma.Api.Data;
using Irma.Api.Domain;
using Irma.Api.Features.Freshness;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Features.Dashboard;

public static class DashboardQuery
{
    private const int ListSize = 10;
    private const int NeedsAttentionSize = 6;

    public static async Task<DashboardDto> Run(
        IrmaDbContext db, StatusFreshnessOptions freshness, TimeProvider time, CancellationToken ct)
    {
        var now = time.GetUtcNow();

        var grouped = await db.People.AsNoTracking()
            .Where(p => p.IsActive)
            .GroupBy(p => p.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(ct);

        int CountOf(ReadinessStatus status) => grouped.FirstOrDefault(g => g.Status == status)?.Count ?? 0;
        var counts = new StatusCounts(
            CountOf(ReadinessStatus.Red),
            CountOf(ReadinessStatus.Yellow),
            CountOf(ReadinessStatus.Green),
            grouped.Sum(g => g.Count));

        var stale = StalePersonnelQuery.Find(db, freshness.CutoffFor(now));
        var staleTotal = await stale.CountAsync(ct);
        var staleTop = await stale.Take(NeedsAttentionSize).ToListAsync(ct);

        var recent = await (
                from c in db.StatusChanges.AsNoTracking()
                join p in db.People.AsNoTracking() on c.PersonId equals p.Id
                where p.IsActive
                orderby c.ChangedAt descending
                select new { Change = c, p.DisplayName })
            .Take(ListSize)
            .ToListAsync(ct);

        var upcoming = await db.Events.AsNoTracking()
            .Where(e => !e.IsCancelled && e.StartsAt >= now)
            .OrderBy(e => e.StartsAt)
            .Take(ListSize)
            .ToListAsync(ct);

        var upcomingEvents = new List<UpcomingEvent>(upcoming.Count);
        foreach (var e in upcoming)
        {
            var origin = e.Location;
            var radiusMeters = Geo.MilesToMeters(e.RadiusMiles);
            var inRadius = await db.People.AsNoTracking()
                .Where(p => p.IsActive && p.Location != null && p.Location.Distance(origin) <= radiusMeters)
                .GroupBy(p => p.Status)
                .Select(g => new { Status = g.Key, Count = g.Count() })
                .ToListAsync(ct);

            upcomingEvents.Add(new UpcomingEvent(
                e.Id,
                e.Title,
                e.StartsAt,
                e.EndsAt,
                e.IsCancelled,
                e.LocationLabel,
                e.RadiusMiles,
                inRadius.Sum(g => g.Count),
                inRadius.FirstOrDefault(g => g.Status == ReadinessStatus.Red)?.Count ?? 0));
        }

        return new DashboardDto(
            counts,
            new NeedsAttention(
                freshness.StaleAfterMonths,
                staleTotal,
                staleTop.Select(s => new NeedsAttentionPerson(s.Id, s.DisplayName, s.Status, s.LastStatusUpdateAt)).ToList()),
            recent.Select(r => new RecentChange(
                r.Change.Id,
                r.Change.PersonId,
                r.DisplayName,
                r.Change.PreviousStatus,
                r.Change.NewStatus,
                r.Change.Note,
                r.Change.ChangedByName,
                r.Change.ChangedAt)).ToList(),
            upcomingEvents);
    }
}
