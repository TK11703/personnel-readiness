using Irma.Api.Data;
using Irma.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

namespace Irma.Api.Endpoints;

public sealed record MeResponse(string DisplayName, string? Email, Guid? PersonId, IReadOnlyList<string> Roles);

public static class MeEndpoints
{
    public static RouteGroupBuilder MapMe(this RouteGroupBuilder group)
    {
        group.MapGet("/me", GetMe)
            .WithName("getMe")
            .RequireAuthorization(Policies.UserOrAdministrator);
        return group;
    }

    private static async Task<Ok<MeResponse>> GetMe(CurrentUser user, IrmaDbContext db, CancellationToken ct)
    {
        var oid = user.ObjectId;
        var person = oid == Guid.Empty
            ? null
            : await db.People.FirstOrDefaultAsync(p => p.IsActive && p.EntraObjectId == oid, ct);

        if (person is null && !string.IsNullOrWhiteSpace(user.Email))
        {
            var email = user.Email;
            person = await db.People.FirstOrDefaultAsync(
                p => p.IsActive && p.EntraObjectId == null && p.Email == email, ct);

            if (person is not null && oid != Guid.Empty)
            {
                person.EntraObjectId = oid;
                await db.SaveChangesAsync(ct);
            }
        }

        return TypedResults.Ok(new MeResponse(user.DisplayName, user.Email, person?.Id, user.KnownRoles));
    }
}
