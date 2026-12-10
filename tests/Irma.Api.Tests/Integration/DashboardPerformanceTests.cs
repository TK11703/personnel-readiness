using System.Diagnostics;
using Irma.Api.Domain;
using NetTopologySuite.Geometries;

namespace Irma.Api.Tests.Integration;

[Trait("Category", "Performance")]
public sealed class DashboardPerformanceTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Dashboard_responds_in_under_3_seconds_with_5000_personnel()
    {
        var statuses = Enum.GetValues<ReadinessStatus>();
        var now = DateTimeOffset.UtcNow;
        await Api.WithDbAsync(async db =>
        {
            for (var i = 0; i < 5000; i++)
            {
                var person = new Person
                {
                    DisplayName = $"Person {i}",
                    Email = $"person{i}@example.test",
                    Status = statuses[i % statuses.Length],
                    Location = new Point(-75 + (i % 100) * 0.01, 40 + (i % 50) * 0.01) { SRID = 4326 },
                    CreatedAt = now,
                    UpdatedAt = now,
                };
                db.People.Add(person);
                db.StatusChanges.Add(new StatusChange
                {
                    PersonId = person.Id,
                    NewStatus = person.Status,
                    ChangedByName = "Seed",
                    ChangedAt = now.AddSeconds(-i),
                });
            }

            await db.SaveChangesAsync();
        });

        var client = Api.CreateClient(TestUser.User());
        await client.GetAsync("/api/v1/dashboard"); // warm-up (JIT, connection pool)

        var timer = Stopwatch.StartNew();
        var response = await client.GetAsync("/api/v1/dashboard");
        timer.Stop();

        response.EnsureSuccessStatusCode();
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(3), $"Dashboard took {timer.Elapsed.TotalSeconds:F2}s");
    }
}
