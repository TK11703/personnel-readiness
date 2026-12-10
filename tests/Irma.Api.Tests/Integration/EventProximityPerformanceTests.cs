using System.Diagnostics;
using Irma.Api.Domain;
using NetTopologySuite.Geometries;

namespace Irma.Api.Tests.Integration;

[Trait("Category", "Performance")]
public sealed class EventProximityPerformanceTests(ApiFixture api) : ApiTestBase(api)
{
    [Fact]
    public async Task Event_detail_responds_in_under_1_second_with_5000_personnel()
    {
        var now = DateTimeOffset.UtcNow;
        await Api.WithDbAsync(async db =>
        {
            for (var i = 0; i < 5000; i++)
            {
                db.People.Add(new Person
                {
                    DisplayName = $"Person {i}",
                    Email = $"person{i}@example.test",
                    Status = (ReadinessStatus)(i % 3),
                    // Spread over about 50 x 50 miles so a 10 mile radius links a few hundred people.
                    Location = new Point(-75 + (i % 100) * 0.007, 40 + (i / 100) * 0.007) { SRID = 4326 },
                    CreatedAt = now,
                    UpdatedAt = now,
                });
            }

            await db.SaveChangesAsync();
        });

        var admin = Api.CreateClient(TestUser.Admin());
        var created = await admin.CreateEventAsync(latitude: 40.17, longitude: -74.65, radiusMiles: 10m);
        await admin.GetEventAsync(created.GetId()); // warm-up

        var timer = Stopwatch.StartNew();
        var detail = await admin.GetEventAsync(created.GetId());
        timer.Stop();

        Assert.NotEmpty(detail.LinkedNames());
        Assert.True(timer.Elapsed < TimeSpan.FromSeconds(1), $"Event detail took {timer.Elapsed.TotalSeconds:F2}s");
    }
}
