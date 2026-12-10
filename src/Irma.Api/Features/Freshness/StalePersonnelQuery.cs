using Irma.Api.Data;
using Irma.Api.Domain;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Features.Freshness;

/// <summary>The one definition of "stale", shared by the dashboard and the stale list so they always agree.</summary>
public static class StalePersonnelQuery
{
    /// <summary>
    /// Active people whose last status update is earlier than <paramref name="cutoff"/>, longest overdue first.
    /// The last update is the newest status change, or the date the person was added if there is none;
    /// Person.UpdatedAt is not used because name, email and address edits also change it.
    /// </summary>
    public static IQueryable<StalePersonDto> Find(IrmaDbContext db, DateTimeOffset cutoff, ReadinessStatus? status = null)
    {
        var people = db.People.AsNoTracking().Where(p => p.IsActive);
        if (status is { } s)
        {
            people = people.Where(p => p.Status == s);
        }

        return from p in people
               let lastUpdate = db.StatusChanges.Where(c => c.PersonId == p.Id).Max(c => (DateTimeOffset?)c.ChangedAt) ?? p.CreatedAt
               where lastUpdate < cutoff
               orderby lastUpdate, p.DisplayName, p.Id
               select new StalePersonDto(p.Id, p.DisplayName, p.Email, p.Status, lastUpdate);
    }
}
