using Irma.Api.Data;
using Irma.Api.Domain;
using Irma.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Features.Personnel;

public static class ChangeStatusHandler
{
    public static async Task<Results<Ok<PersonDto>, NotFound>> Change(
        Guid id, StatusChangeInput input, IrmaDbContext db, CurrentUser user, TimeProvider time, CancellationToken ct)
    {
        await using var transaction = await db.Database.BeginTransactionAsync(ct);

        // A no-op update takes the row lock first, so concurrent changes are serialized and the
        // history timestamp (taken afterwards) follows commit order: the later change wins.
        var locked = await db.People.Where(p => p.Id == id && p.IsActive)
            .ExecuteUpdateAsync(s => s.SetProperty(p => p.UpdatedAt, p => p.UpdatedAt), ct);
        if (locked == 0)
        {
            return TypedResults.NotFound();
        }

        var person = await db.People.FirstAsync(p => p.Id == id, ct);
        var now = time.GetUtcNow();
        var previous = person.Status;

        person.Status = input.Status!.Value;
        person.UpdatedAt = now;
        db.StatusChanges.Add(new StatusChange
        {
            PersonId = id,
            PreviousStatus = previous,
            NewStatus = person.Status,
            Note = string.IsNullOrWhiteSpace(input.Note) ? null : input.Note,
            ChangedByObjectId = user.ObjectId,
            ChangedByName = user.DisplayName,
            ChangedAt = now,
        });

        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return TypedResults.Ok(PersonDto.From(person));
    }

    public static async Task<Results<Ok<List<StatusChangeDto>>, NotFound>> History(
        Guid id, IrmaDbContext db, CancellationToken ct)
    {
        if (!await db.People.AnyAsync(p => p.Id == id && p.IsActive, ct))
        {
            return TypedResults.NotFound();
        }

        var changes = await db.StatusChanges.AsNoTracking()
            .Where(c => c.PersonId == id)
            .OrderByDescending(c => c.ChangedAt)
            .ToListAsync(ct);

        return TypedResults.Ok(changes.Select(StatusChangeDto.From).ToList());
    }
}
