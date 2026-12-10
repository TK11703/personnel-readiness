#:project ../../src/Irma.Api/Irma.Api.csproj
#:property PublishAot=false

using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Irma.Api.Data;
using Irma.Api.Domain;
using Irma.Api.Features;
using Irma.Api.Features.Events;
using Microsoft.EntityFrameworkCore;
using NetTopologySuite.Geometries;

if (args.Length < 2 || args[0] is not ("prepare" or "dry-run" or "seed-local" or "copy-to-azure"))
{
    Console.Error.WriteLine("Usage: seed-synthetic-events.cs prepare <people-manifest.json> <events-manifest.json> <first-year> <creator-object-id> | dry-run <events-manifest.json> | seed-local <events-manifest.json> | copy-to-azure <events-manifest.json> <server-fqdn> <database>");
    return 2;
}

if (args[0] == "prepare")
{
    if (args.Length != 5)
        throw new ArgumentException("prepare requires the verified people manifest, output path, first year, and creator object ID.");
    if (File.Exists(args[2]))
        throw new InvalidOperationException("Manifest already exists; reuse it for duplicate-free reruns.");
    var firstYear = int.Parse(args[3]);
    var creatorId = Guid.Parse(args[4]);
    if (firstYear <= DateTimeOffset.UtcNow.Year || creatorId == Guid.Empty)
        throw new ArgumentException("Use a future first calendar year and a nonempty creator object ID.");
    var addresses = JsonSerializer.Deserialize<List<PublicAddress>>(await File.ReadAllTextAsync(args[1]))!
        .Where(address => address.Confidence == "High" && !string.IsNullOrWhiteSpace(address.SourceUrl))
        .DistinctBy(address => address.Address, StringComparer.OrdinalIgnoreCase)
        .GroupBy(address => address.State).OrderBy(group => group.Key)
        .SelectMany(group => group.Select((address, index) => (Address: address, Index: index)))
        .OrderBy(item => item.Index).ThenBy(item => item.Address.State)
        .Take(100).Select(item => item.Address).ToArray();
    if (addresses.Length != 100 || addresses.Select(address => address.State).Distinct().Count() != 50)
        throw new InvalidOperationException("Expected 100 distinct, previously verified public addresses covering all 50 states.");
    string[] activities = ["Readiness Workshop", "Regional Exercise", "Coordination Meeting", "Response Planning", "Preparedness Training"];
    var createdAt = DateTimeOffset.UtcNow;
    var records = addresses.Select((address, index) =>
    {
        var year = firstYear + index / 25;
        var startsAt = new DateTimeOffset(year, 1, 15, 16, 0, 0, TimeSpan.Zero).AddDays(index % 25 * 14);
        var key = $"irma-demo-event-v1:{year}:{index % 25 + 1:D2}";
        return new EventSeed(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes(key)).AsSpan(0, 16)),
            $"[Demo] {address.State} {activities[index % activities.Length]} {year}", startsAt,
            startsAt.AddHours(6), 50m + index * 13 % 51, creatorId, createdAt, address);
    }).ToList();
    Validate(records);
    await File.WriteAllTextAsync(args[2], JsonSerializer.Serialize(records, new JsonSerializerOptions { WriteIndented = true }));
    Console.WriteLine($"Saved {records.Count} demo events for {firstYear}-{firstYear + 3} with 100 distinct verified public addresses.");
    return 0;
}

if (args[0] == "copy-to-azure" ? args.Length != 4 : args.Length != 2)
    throw new ArgumentException("Unexpected arguments for the selected operation.");
var manifest = JsonSerializer.Deserialize<List<EventSeed>>(await File.ReadAllTextAsync(args[1]))!;
Validate(manifest);
var expected = manifest.Select(ToEvent).ToList();
var ids = expected.Select(item => item.Id).ToArray();
var localConnection = Environment.GetEnvironmentVariable("IRMA_SEED_LOCAL_CONNECTION")
    ?? throw new InvalidOperationException("IRMA_SEED_LOCAL_CONNECTION is required.");
var copying = args[0] == "copy-to-azure";
if (copying)
{
    await using var local = OpenContext(localConnection);
    var localEvents = await local.Events.AsNoTracking().Where(item => ids.Contains(item.Id)).ToListAsync();
    Verify(expected, localEvents);
    expected = localEvents;
}

var destinationConnection = copying
    ? new Microsoft.Data.SqlClient.SqlConnectionStringBuilder
    {
        DataSource = $"tcp:{args[2]},1433",
        InitialCatalog = args[3],
        Authentication = Microsoft.Data.SqlClient.SqlAuthenticationMethod.ActiveDirectoryDefault,
        Encrypt = true,
        ConnectTimeout = 60,
    }.ConnectionString
    : localConnection;
await using var destination = OpenContext(destinationConnection);
await using var transaction = await destination.Database.BeginTransactionAsync(IsolationLevel.Serializable);
var before = await destination.Events.CountAsync();
var titles = expected.Select(item => item.Title).ToArray();
var existing = await destination.Events.AsNoTracking()
    .Where(item => ids.Contains(item.Id) || titles.Contains(item.Title)).ToListAsync();
Verify(expected.Where(item => existing.Any(current => current.Id == item.Id)).ToList(), existing);
var existingIds = existing.Select(item => item.Id).ToHashSet();
var added = expected.Where(item => !existingIds.Contains(item.Id)).ToList();
destination.Events.AddRange(added);
await destination.SaveChangesAsync();
destination.ChangeTracker.Clear();
var persisted = await destination.Events.AsNoTracking().Where(item => ids.Contains(item.Id)).ToListAsync();
Verify(expected, persisted);
var after = await destination.Events.CountAsync();
if (after != before + added.Count)
    throw new InvalidOperationException("Unexpected destination count; no changes committed.");
if (args[0] == "dry-run")
    await transaction.RollbackAsync();
else
    await transaction.CommitAsync();
Console.WriteLine($"{(copying ? "Azure copy" : "Local seed")}: verified {persisted.Count} events; added {added.Count}; total {before} -> {after}; {(args[0] == "dry-run" ? "ROLLED BACK" : "COMMITTED")}.");
foreach (var group in persisted.GroupBy(item => item.StartsAt.Year).OrderBy(group => group.Key))
    Console.WriteLine($"{group.Key}: {group.Count()} events; radius {group.Min(item => item.RadiusMiles)}-{group.Max(item => item.RadiusMiles)} miles.");
return 0;

static IrmaDbContext OpenContext(string connection) => new(new DbContextOptionsBuilder<IrmaDbContext>()
    .UseSqlServer(connection, sql => sql.UseNetTopologySuite()).Options);

static void Validate(List<EventSeed> records)
{
    var years = records.GroupBy(record => record.StartsAt.Year).OrderBy(group => group.Key).ToArray();
    if (records.Count != 100 || records.Select(record => record.Id).Distinct().Count() != 100 ||
        records.Select(record => record.Source.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 100 ||
        records.Select(record => record.Source.State).Distinct().Count() != 50 ||
        years.Length != 4 || years.Any(group => group.Count() != 25) || years[^1].Key - years[0].Key != 3)
        throw new InvalidOperationException("Expected 100 distinct events and addresses across 50 states, with 25 events in each of four consecutive years.");
    var validator = new EventInputValidator();
    foreach (var record in records)
    {
        var result = validator.Validate(new EventInput(record.Title, record.StartsAt, record.EndsAt,
            new GeoPoint(record.Source.Latitude, record.Source.Longitude),
            $"Demo location: {record.Source.Organization}", record.RadiusMiles, record.Source.Address));
        if (!result.IsValid || record.RadiusMiles is < 50m or > 100m || record.EndsAt.Year != record.StartsAt.Year ||
            record.CreatedByObjectId == Guid.Empty || record.Source.Confidence != "High" ||
            record.Source.VerifiedAt == default || string.IsNullOrWhiteSpace(record.Source.SourceUrl))
            throw new InvalidOperationException($"Invalid demo event {record.Id}: {result}");
    }
}

static Event ToEvent(EventSeed record) => new()
{
    Id = record.Id,
    Title = record.Title,
    StartsAt = record.StartsAt,
    EndsAt = record.EndsAt,
    Location = new Point(record.Source.Longitude, record.Source.Latitude) { SRID = 4326 },
    LocationLabel = $"Demo location: {record.Source.Organization}",
    Address = record.Source.Address,
    RadiusMiles = record.RadiusMiles,
    CreatedByObjectId = record.CreatedByObjectId,
    CreatedAt = record.CreatedAt,
    UpdatedAt = record.CreatedAt,
};

static void Verify(List<Event> expected, List<Event> actual)
{
    var byId = actual.ToDictionary(item => item.Id);
    if (expected.Count != actual.Count)
        throw new InvalidOperationException("Missing events or conflicting demo IDs/titles; no existing data will be overwritten.");
    foreach (var item in expected)
    {
        if (!byId.TryGetValue(item.Id, out var saved) || saved.Title != item.Title ||
            saved.StartsAt != item.StartsAt || saved.EndsAt != item.EndsAt || saved.Address != item.Address ||
            saved.LocationLabel != item.LocationLabel || saved.RadiusMiles != item.RadiusMiles ||
            saved.IsCancelled != item.IsCancelled || saved.CreatedByObjectId != item.CreatedByObjectId ||
            saved.CreatedAt != item.CreatedAt || saved.UpdatedAt != item.UpdatedAt ||
            saved.Location is null || saved.Location.SRID != 4326 ||
            Math.Abs(saved.Location.X - item.Location.X) > 0.00000001 ||
            Math.Abs(saved.Location.Y - item.Location.Y) > 0.00000001)
            throw new InvalidOperationException($"Event {item.Id} differs from the verified batch; no changes committed.");
    }
}

sealed record PublicAddress(string Address, double Latitude, double Longitude, DateTimeOffset VerifiedAt,
    string Confidence, string SourceId, string SourceAddress, string Organization, string State, string SourceUrl);

sealed record EventSeed(Guid Id, string Title, DateTimeOffset StartsAt, DateTimeOffset EndsAt,
    decimal RadiusMiles, Guid CreatedByObjectId, DateTimeOffset CreatedAt, PublicAddress Source);