using Irma.Api.Data;
using Irma.Api.Features.Dashboard;
using Irma.Api.Features.Freshness;
using Irma.Api.Security;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Options;

namespace Irma.Api.Endpoints;

public static class DashboardEndpoints
{
    public static RouteGroupBuilder MapDashboard(this RouteGroupBuilder group)
    {
        group.MapGet("/dashboard", async Task<Ok<DashboardDto>> (
                IrmaDbContext db, IOptions<StatusFreshnessOptions> freshness, TimeProvider time, CancellationToken ct) =>
                TypedResults.Ok(await DashboardQuery.Run(db, freshness.Value, time, ct)))
            .WithName("getDashboard")
            .RequireAuthorization(Policies.UserOrAdministrator);

        return group;
    }
}
