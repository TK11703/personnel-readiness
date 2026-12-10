using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Tests.Integration;

/// <summary>Backdates history so tests can build stale and fresh people without waiting.</summary>
public static class StaleDataHelpers
{
    /// <summary>Makes <paramref name="when"/> the person's last status update (and the date they were added).</summary>
    public static Task SetLastStatusUpdateAsync(this ApiFixture api, Guid personId, DateTimeOffset when) =>
        api.WithDbAsync(async db =>
        {
            await db.StatusChanges.Where(c => c.PersonId == personId)
                .ExecuteUpdateAsync(s => s.SetProperty(c => c.ChangedAt, when));
            await db.People.Where(p => p.Id == personId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CreatedAt, when));
        });

    /// <summary>A person who never changed status: no history rows, measured from <paramref name="createdAt"/>.</summary>
    public static Task RemoveStatusHistoryAsync(this ApiFixture api, Guid personId, DateTimeOffset createdAt) =>
        api.WithDbAsync(async db =>
        {
            await db.StatusChanges.Where(c => c.PersonId == personId).ExecuteDeleteAsync();
            await db.People.Where(p => p.Id == personId)
                .ExecuteUpdateAsync(s => s.SetProperty(p => p.CreatedAt, createdAt));
        });
}
