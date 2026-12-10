using Irma.Api.Data;
using Irma.Api.Domain;
using Irma.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Features.Events;

public static class EventHandlers
{
    public static async Task<Results<Ok<List<EventSummary>>, ValidationProblem>> List(
        DateTimeOffset from, DateTimeOffset to, IrmaDbContext db, CancellationToken ct)
    {
        if (to < from)
        {
            return TypedResults.ValidationProblem(new Dictionary<string, string[]>
            {
                ["to"] = ["'to' must not be before 'from'."],
            });
        }

        var events = await db.Events.AsNoTracking()
            .Where(e => e.StartsAt <= to && e.EndsAt >= from)
            .OrderBy(e => e.StartsAt).ThenBy(e => e.Title)
            .ToListAsync(ct);

        return TypedResults.Ok(events.Select(ToSummary).ToList());
    }

    public static async Task<Results<Ok<EventDetail>, NotFound>> Get(Guid id, IrmaDbContext db, CancellationToken ct)
    {
        var e = await db.Events.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        return e is null ? TypedResults.NotFound() : TypedResults.Ok(await EventProximityQuery.BuildDetail(db, e, ct));
    }

    public static async Task<Created<EventDetail>> Create(
        EventInput input, IrmaDbContext db, CurrentUser user, TimeProvider time, CancellationToken ct)
    {
        var now = time.GetUtcNow();
        var e = new Event
        {
            Title = input.Title.Trim(),
            StartsAt = input.StartsAt,
            EndsAt = input.EndsAt,
            Location = input.Location!.ToPoint(),
            LocationLabel = string.IsNullOrWhiteSpace(input.LocationLabel) ? null : input.LocationLabel.Trim(),
            Address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim(),
            RadiusMiles = input.RadiusMiles,
            CreatedByObjectId = user.ObjectId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        db.Events.Add(e);
        await db.SaveChangesAsync(ct);

        return TypedResults.Created($"/api/v1/events/{e.Id}", await EventProximityQuery.BuildDetail(db, e, ct));
    }

    public static async Task<Results<Ok<EventDetail>, NotFound>> Update(
        Guid id, EventInput input, IrmaDbContext db, TimeProvider time, CancellationToken ct)
    {
        var e = await db.Events.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null)
        {
            return TypedResults.NotFound();
        }

        // IsCancelled is deliberately not editable here: cancelled events cannot be reactivated.
        e.Title = input.Title.Trim();
        e.StartsAt = input.StartsAt;
        e.EndsAt = input.EndsAt;
        e.Location = input.Location!.ToPoint();
        e.LocationLabel = string.IsNullOrWhiteSpace(input.LocationLabel) ? null : input.LocationLabel.Trim();
        // The value received is the complete new address: null or blank clears it.
        e.Address = string.IsNullOrWhiteSpace(input.Address) ? null : input.Address.Trim();
        e.RadiusMiles = input.RadiusMiles;
        e.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);

        return TypedResults.Ok(await EventProximityQuery.BuildDetail(db, e, ct));
    }

    public static async Task<Results<Ok<EventDetail>, NotFound>> Cancel(
        Guid id, IrmaDbContext db, TimeProvider time, CancellationToken ct)
    {
        var e = await db.Events.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (e is null)
        {
            return TypedResults.NotFound();
        }

        if (!e.IsCancelled)
        {
            e.IsCancelled = true;
            e.UpdatedAt = time.GetUtcNow();
            await db.SaveChangesAsync(ct);
        }

        return TypedResults.Ok(await EventProximityQuery.BuildDetail(db, e, ct));
    }

    private static EventSummary ToSummary(Event e) => new(e.Id, e.Title, e.StartsAt, e.EndsAt, e.IsCancelled);
}
