using Irma.Api.Data;
using Irma.Api.Domain;
using Irma.Api.Features.Geocoding;
using Irma.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Features.Personnel;

public static class PersonnelHandlers
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;

    public static async Task<Ok<PersonnelPage>> List(
        IrmaDbContext db, ReadinessStatus? status, string? search, int? page, int? pageSize, CancellationToken ct)
    {
        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);

        var query = db.People.AsNoTracking().Where(p => p.IsActive);
        if (status is { } s)
        {
            query = query.Where(p => p.Status == s);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var term = search.Trim();
            query = query.Where(p => p.DisplayName.Contains(term) || p.Email.Contains(term));
        }

        var total = await query.CountAsync(ct);
        var items = await query
            .OrderBy(p => p.DisplayName).ThenBy(p => p.Id)
            .Skip((pageNumber - 1) * size).Take(size)
            .ToListAsync(ct);

        return TypedResults.Ok(new PersonnelPage(items.Select(PersonDto.From).ToList(), total, pageNumber, size));
    }

    public static async Task<Results<Ok<PersonDto>, NotFound>> Get(Guid id, IrmaDbContext db, CancellationToken ct)
    {
        var person = await db.People.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id && p.IsActive, ct);
        return person is null ? TypedResults.NotFound() : TypedResults.Ok(PersonDto.From(person));
    }

    public static async Task<Results<Created<PersonDto>, Conflict<string>, ProblemHttpResult>> Create(
        PersonInput input, IrmaDbContext db, IGeocoder geocoder, CurrentUser user, TimeProvider time, CancellationToken ct)
    {
        if (await db.People.AnyAsync(p => p.Email == input.Email, ct))
        {
            return EmailInUse;
        }

        var now = time.GetUtcNow();
        var person = new Person
        {
            DisplayName = input.DisplayName.Trim(),
            Email = input.Email.Trim(),
            Status = input.Status ?? ReadinessStatus.Green,
            CreatedAt = now,
            UpdatedAt = now,
        };

        // Coordinates only ever come from geocoding the address; a failed lookup creates nothing.
        if (!string.IsNullOrWhiteSpace(input.Address))
        {
            var outcome = await geocoder.GeocodeAsync(AddressText.Normalize(input.Address), ct);
            if (outcome is not GeocodeOutcome.Success success)
            {
                return AddressProblems.ToResult(outcome);
            }

            ApplyMatch(person, success.Match, now);
        }

        // The person and the initial history row are saved together or not at all.
        db.People.Add(person);
        db.StatusChanges.Add(new StatusChange
        {
            PersonId = person.Id,
            PreviousStatus = null,
            NewStatus = person.Status,
            ChangedByObjectId = user.ObjectId,
            ChangedByName = user.DisplayName,
            ChangedAt = now,
        });

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A concurrent request may have taken the email between the check and the save.
            db.ChangeTracker.Clear();
            if (await db.People.AnyAsync(p => p.Email == input.Email, ct))
            {
                return EmailInUse;
            }

            throw;
        }

        return TypedResults.Created($"/api/v1/personnel/{person.Id}", PersonDto.From(person));
    }

    public static async Task<Results<Ok<PersonDto>, NotFound, Conflict<string>, ProblemHttpResult>> Update(
        Guid id, PersonInput input, IrmaDbContext db, IGeocoder geocoder, TimeProvider time, CancellationToken ct)
    {
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == id && p.IsActive, ct);
        if (person is null)
        {
            return TypedResults.NotFound();
        }

        if (await db.People.AnyAsync(p => p.Id != id && p.Email == input.Email, ct))
        {
            return EmailInUse;
        }

        var now = time.GetUtcNow();

        // Resolve the address before changing anything so a failed lookup leaves the person exactly as it was.
        // null = keep the stored address and coordinates (also for legacy coordinate-only people);
        // blank = clear them; the same address as stored = keep; otherwise geocode.
        AddressMatch? match = null;
        var clear = false;
        if (input.Address is not null)
        {
            if (string.IsNullOrWhiteSpace(input.Address))
            {
                clear = person.Address is not null || person.Location is not null;
            }
            else if (!AddressText.Same(input.Address, person.Address))
            {
                var outcome = await geocoder.GeocodeAsync(AddressText.Normalize(input.Address), ct);
                if (outcome is not GeocodeOutcome.Success success)
                {
                    return AddressProblems.ToResult(outcome);
                }

                match = success.Match;
            }
        }

        // Status is changed only through the status endpoint so every change reaches the history.
        person.DisplayName = input.DisplayName.Trim();
        person.Email = input.Email.Trim();
        if (match is not null)
        {
            ApplyMatch(person, match, now);
        }
        else if (clear)
        {
            person.Address = null;
            person.Location = null;
            person.LocationResolvedAt = null;
        }

        person.UpdatedAt = now;

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            db.ChangeTracker.Clear();
            if (await db.People.AnyAsync(p => p.Id != id && p.Email == input.Email, ct))
            {
                return EmailInUse;
            }

            throw;
        }

        return TypedResults.Ok(PersonDto.From(person));
    }

    public static async Task<Results<NoContent, NotFound>> Remove(
        Guid id, IrmaDbContext db, TimeProvider time, CancellationToken ct)
    {
        var person = await db.People.FirstOrDefaultAsync(p => p.Id == id && p.IsActive, ct);
        if (person is null)
        {
            return TypedResults.NotFound();
        }

        // Deactivate rather than delete so the status history is retained.
        person.IsActive = false;
        person.UpdatedAt = time.GetUtcNow();
        await db.SaveChangesAsync(ct);
        return TypedResults.NoContent();
    }

    private static void ApplyMatch(Person person, AddressMatch match, DateTimeOffset now)
    {
        person.Address = match.FormattedAddress;
        person.Location = match.Location.ToPoint();
        person.LocationResolvedAt = now;
    }

    private static Conflict<string> EmailInUse => TypedResults.Conflict("A person with this email already exists.");
}
