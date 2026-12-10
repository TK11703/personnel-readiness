using System.Diagnostics;
using Irma.Api.Domain;

namespace Irma.Api.Tests.Integration;

[Trait("Category", "Performance")]
public sealed class StalePerformanceTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Dashboard_and_stale_list_respond_in_under_3_seconds_with_5000_personnel()
    {
        var statuses = Enum.GetValues<ReadinessStatus>();
        var now = DateTimeOffset.UtcNow;
        await Api.WithDbAsync(async db =>
        {
            for (var i = 0; i < 5000; i++)
            {
                var lastUpdate = i % 2 == 0 ? now.AddMonths(-4).AddMinutes(-i) : now.AddDays(-1).AddMinutes(-i);
                var person = new Person
                {
                    DisplayName = $"Person {i}",
                    Email = $"person{i}@example.test",
                    Status = statuses[i % statuses.Length],
                    CreatedAt = lastUpdate.AddMonths(-1),
                    UpdatedAt = lastUpdate,
                };
                db.People.Add(person);
                db.StatusChanges.Add(new StatusChange
                {
                    PersonId = person.Id,
                    NewStatus = person.Status,
                    ChangedByName = "Seed",
                    ChangedAt = lastUpdate,
                });
            }

            await db.SaveChangesAsync();
        });

        var client = Api.CreateClient(TestUser.User());
        await client.GetAsync("/api/v1/dashboard"); // warm-up (JIT, connection pool)
        await client.GetAsync("/api/v1/personnel/stale");

        var dashboardTimer = Stopwatch.StartNew();
        var dashboard = await client.GetAsync("/api/v1/dashboard");
        dashboardTimer.Stop();

        var listTimer = Stopwatch.StartNew();
        var list = await client.GetAsync("/api/v1/personnel/stale");
        listTimer.Stop();

        dashboard.EnsureSuccessStatusCode();
        list.EnsureSuccessStatusCode();
        Assert.True(dashboardTimer.Elapsed < TimeSpan.FromSeconds(3), $"Dashboard took {dashboardTimer.Elapsed.TotalSeconds:F2}s");
        Assert.True(listTimer.Elapsed < TimeSpan.FromSeconds(3), $"Stale list took {listTimer.Elapsed.TotalSeconds:F2}s");
    }
}
