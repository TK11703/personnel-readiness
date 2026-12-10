using Irma.Api.Data;
using Irma.Api.Domain;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Irma.Api.Features.Freshness;

public static class StalePersonnelHandler
{
    private const int DefaultPageSize = 50;
    private const int MaxPageSize = 200;

    public static async Task<Ok<StalePersonnelPage>> List(
        IrmaDbContext db,
        IOptions<StatusFreshnessOptions> options,
        TimeProvider time,
        ReadinessStatus? status,
        int? page,
        int? pageSize,
        CancellationToken ct)
    {
        var pageNumber = Math.Max(1, page ?? 1);
        var size = Math.Clamp(pageSize ?? DefaultPageSize, 1, MaxPageSize);

        var query = StalePersonnelQuery.Find(db, options.Value.CutoffFor(time.GetUtcNow()), status);

        var total = await query.CountAsync(ct);
        var items = await query.Skip((pageNumber - 1) * size).Take(size).ToListAsync(ct);

        return TypedResults.Ok(new StalePersonnelPage(options.Value.StaleAfterMonths, items, total, pageNumber, size));
    }
}
