#:project ../../src/Irma.Api/Irma.Api.csproj
#:property PublishAot=false

using System.Collections.Concurrent;
using System.Data;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Azure.Identity;
using Irma.Api.Data;
using Irma.Api.Domain;
using Irma.Api.Features.Geocoding;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using NetTopologySuite.Geometries;

if (args.Length < 2 || args[0] is not ("prepare" or "dry-run" or "seed-local" or "copy-to-azure"))
{
    Console.Error.WriteLine("Usage: seed-synthetic-people.cs prepare <manifest.json> [count] | dry-run <manifest.json> | seed-local <manifest.json> | copy-to-azure <manifest.json> <server-fqdn> <database>");
    return 2;
}

var jsonOptions = new JsonSerializerOptions { WriteIndented = true };
if (args[0] == "prepare")
{
    if (File.Exists(args[1]))
        throw new InvalidOperationException("Manifest already exists; reuse it rather than replacing verified addresses.");
    var count = args.Length > 2 ? int.Parse(args[2]) : 1000;
    if (count is < 1 or > 1000)
        throw new ArgumentOutOfRangeException(nameof(count));
    var records = await Prepare(count);
    await File.WriteAllTextAsync(args[1], JsonSerializer.Serialize(records, jsonOptions));
    Console.WriteLine($"Saved {records.Count} distinct, high-confidence public addresses to {args[1]}.");
    return 0;
}

var manifest = JsonSerializer.Deserialize<List<SeedRecord>>(await File.ReadAllTextAsync(args[1]))!;
if (manifest.Count != 1000 || manifest.Select(record => record.Id).Distinct().Count() != 1000 ||
    manifest.Select(record => record.Address).Distinct(StringComparer.OrdinalIgnoreCase).Count() != 1000 ||
    manifest.Any(record => record.Confidence != "High" || record.SourceId.Length == 0 ||
        string.IsNullOrWhiteSpace(record.Address) || record.Latitude is < -90 or > 90 ||
        record.Longitude is < -180 or > 180))
    throw new InvalidOperationException("Seeding requires exactly 1000 distinct verified synthetic records.");

var localConnection = Required("IRMA_SEED_LOCAL_CONNECTION");
await using var local = OpenContext(localConnection);
var ids = manifest.Select(record => record.Id).ToArray();
var expected = manifest.Select(ToPerson).ToList();
var copying = args[0] == "copy-to-azure";
if (copying)
{
    if (args.Length != 4)
        throw new ArgumentException("copy-to-azure requires the destination server and database.");
    var localPeople = await local.People.AsNoTracking().Where(person => ids.Contains(person.Id)).ToListAsync();
    Verify(expected, localPeople);
    expected = localPeople;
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
var before = await destination.People.CountAsync();
var emails = expected.Select(person => person.Email).ToArray();
var existing = await destination.People.AsNoTracking()
    .Where(person => ids.Contains(person.Id) || emails.Contains(person.Email)).ToListAsync();
Verify(expected.Where(person => existing.Any(current => current.Id == person.Id)).ToList(), existing);
var existingIds = existing.Select(person => person.Id).ToHashSet();
var added = expected.Where(person => !existingIds.Contains(person.Id)).ToList();
destination.People.AddRange(added);
await destination.SaveChangesAsync();
destination.ChangeTracker.Clear();
var persisted = await destination.People.AsNoTracking().Where(person => ids.Contains(person.Id)).ToListAsync();
Verify(expected, persisted);
var after = await destination.People.CountAsync();
if (after != before + added.Count)
    throw new InvalidOperationException("Unexpected destination count; transaction will roll back.");
if (args[0] == "dry-run")
    await transaction.RollbackAsync();
else
    await transaction.CommitAsync();
Console.WriteLine($"{(copying ? "Azure copy" : "Local seed")}: verified {persisted.Count} records; added {added.Count}; total {before} -> {after}; {(args[0] == "dry-run" ? "ROLLED BACK" : "COMMITTED")}.");
foreach (var group in persisted.GroupBy(person => person.Status).OrderBy(group => group.Key))
    Console.WriteLine($"{group.Key}: {group.Count()}");
return 0;

static string Required(string name) => Environment.GetEnvironmentVariable(name)
    ?? throw new InvalidOperationException($"{name} is required.");

static IrmaDbContext OpenContext(string connection) => new(new DbContextOptionsBuilder<IrmaDbContext>()
    .UseSqlServer(connection, sql => sql.UseNetTopologySuite()).Options);

static Person ToPerson(SeedRecord record) => new()
{
    Id = record.Id,
    DisplayName = record.DisplayName,
    Email = record.Email,
    Status = Enum.Parse<ReadinessStatus>(record.Status),
    Address = record.Address,
    Location = new Point(record.Longitude, record.Latitude) { SRID = 4326 },
    LocationResolvedAt = record.VerifiedAt,
    IsActive = true,
    CreatedAt = record.VerifiedAt,
    UpdatedAt = record.VerifiedAt,
};

static void Verify(List<Person> expected, List<Person> actual)
{
    var byId = actual.ToDictionary(person => person.Id);
    if (expected.Count != actual.Count)
        throw new InvalidOperationException("Missing records or conflicting synthetic IDs/emails; no existing data will be overwritten.");
    foreach (var person in expected)
    {
        if (!byId.TryGetValue(person.Id, out var saved) || saved.DisplayName != person.DisplayName ||
            saved.Email != person.Email || saved.Status != person.Status || saved.EntraObjectId != person.EntraObjectId ||
            saved.Address != person.Address || saved.LocationResolvedAt != person.LocationResolvedAt ||
            saved.IsActive != person.IsActive || saved.CreatedAt != person.CreatedAt || saved.UpdatedAt != person.UpdatedAt ||
            saved.Location is null || person.Location is null || saved.Location.SRID != 4326 ||
            Math.Abs(saved.Location.X - person.Location.X) > 0.00000001 ||
            Math.Abs(saved.Location.Y - person.Location.Y) > 0.00000001)
            throw new InvalidOperationException($"Record {person.Id} differs from the verified batch; no changes committed.");
    }
}

static async Task<List<SeedRecord>> Prepare(int count)
{
    using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(90) };
    var credential = new ClientSecretCredential(Required("AZURE_TENANT_ID"), Required("AZURE_CLIENT_ID"),
        Required("AZURE_CLIENT_SECRET"), new ClientSecretCredentialOptions
        {
            AuthorityHost = AzureAuthorityHosts.AzureGovernment,
        });
    var geocoder = new AzureMapsGeocoder(http, credential, Options.Create(new AzureMapsOptions
    {
        ClientId = Required("IRMA_SEED_MAPS_CLIENT_ID"),
        Endpoint = Required("IRMA_SEED_MAPS_ENDPOINT"),
    }), NullLogger<AzureMapsGeocoder>.Instance);
    const string sourceUrl = "https://api.fdic.gov/banks/locations?limit=10000&format=json&filters=SERVTYPE%3A11&fields=UNINUM,NAME,ADDRESS,CITY,STALP,ZIP,LATITUDE,LONGITUDE";
    using var source = JsonDocument.Parse(await http.GetStringAsync(sourceUrl));
    var states = "AL AK AZ AR CA CO CT DE FL GA HI ID IL IN IA KS KY LA ME MD MA MI MN MS MO MT NE NV NH NJ NM NY NC ND OH OK OR PA RI SC SD TN TX UT VT VA WA WV WI WY".Split(' ').ToHashSet();
    var candidates = source.RootElement.GetProperty("data").EnumerateArray()
        .Select(item => item.GetProperty("data"))
        .Where(item => states.Contains(item.GetProperty("STALP").GetString()!) &&
            item.TryGetProperty("LATITUDE", out var latitude) && latitude.ValueKind == JsonValueKind.Number &&
            item.TryGetProperty("LONGITUDE", out var longitude) && longitude.ValueKind == JsonValueKind.Number)
        .GroupBy(item => item.GetProperty("STALP").GetString())
        .OrderBy(group => group.Key)
        .SelectMany(group => group.Select((item, index) => (Item: item, Index: index)))
        .OrderBy(candidate => candidate.Index).ThenBy(candidate => candidate.Item.GetProperty("STALP").GetString())
        .Select(candidate => candidate.Item).ToList();
    var accepted = new List<VerifiedAddress>();
    var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    var uniqueLocations = new HashSet<string>();
    for (var offset = 0; offset < candidates.Count && accepted.Count < count; offset += 20)
    {
        var matches = new ConcurrentBag<(int Index, VerifiedAddress Address)>();
        var batch = candidates.Skip(offset).Take(Math.Min(20, count - accepted.Count)).ToArray();
        await Parallel.ForEachAsync(Enumerable.Range(0, batch.Length), new ParallelOptions { MaxDegreeOfParallelism = 4 }, async (index, cancellation) =>
        {
            var item = batch[index];
            var input = $"{item.GetProperty("ADDRESS").GetString()}, {item.GetProperty("CITY").GetString()}, {item.GetProperty("STALP").GetString()} {item.GetProperty("ZIP").GetString()}, USA";
            var outcome = await geocoder.GeocodeAsync(input, cancellation);
            if (outcome is GeocodeOutcome.Unavailable)
                throw new InvalidOperationException("Azure Maps is unavailable; stop rather than fabricating verified addresses.");
            if (outcome is not GeocodeOutcome.Success success || success.Match.Confidence != "High")
                return;
            var location = success.Match.Location;
            if (Math.Abs(location.Latitude - item.GetProperty("LATITUDE").GetDouble()) > 0.01 ||
                Math.Abs(location.Longitude - item.GetProperty("LONGITUDE").GetDouble()) > 0.02)
                return;
            matches.Add((index, new VerifiedAddress(item.GetProperty("UNINUM").ToString(), input,
                item.GetProperty("NAME").GetString()!, item.GetProperty("STALP").GetString()!,
                success.Match.FormattedAddress, location.Latitude, location.Longitude, DateTimeOffset.UtcNow)));
        });
        foreach (var match in matches.OrderBy(match => match.Index))
        {
            var locationKey = FormattableString.Invariant($"{match.Address.Latitude:F5},{match.Address.Longitude:F5}");
            if (unique.Contains(match.Address.Address) || uniqueLocations.Contains(locationKey))
                continue;
            unique.Add(match.Address.Address);
            uniqueLocations.Add(locationKey);
            accepted.Add(match.Address);
        }
        Console.WriteLine($"Verified {accepted.Count}/{count} distinct public addresses ({Math.Min(offset + batch.Length, candidates.Count)} candidates checked).");
    }
    if (accepted.Count != count)
        throw new InvalidOperationException($"Only {accepted.Count} unique addresses verified; no manifest saved.");
    string[] firstNames = ["Alex", "Amelia", "Andre", "Avery", "Benjamin", "Blair", "Cameron", "Caroline", "Casey", "Charlotte", "Daniel", "Devon", "Elena", "Elliot", "Emery", "Ethan", "Gabriel", "Grace", "Harper", "Isabel", "Jamie", "Jordan", "Julian", "Kai", "Leah", "Logan", "Maya", "Morgan", "Naomi", "Noah", "Olivia", "Parker", "Quinn", "Riley", "Rowan", "Samira", "Sofia", "Taylor", "Theo", "Vivian"];
    string[] lastNames = ["Adams", "Bennett", "Brooks", "Campbell", "Carter", "Chen", "Davis", "Diaz", "Ellis", "Foster", "Garcia", "Grant", "Hayes", "Johnson", "Kim", "Lee", "Martinez", "Morgan", "Nguyen", "Patel", "Reed", "Rivera", "Shah", "Turner", "Williams"];
    return accepted.Select((address, index) =>
    {
        var email = $"synthetic.person{index + 1:D4}@example.invalid";
        return new SeedRecord(new Guid(SHA256.HashData(Encoding.UTF8.GetBytes("irma-demo-v1:" + email)).AsSpan(0, 16)),
            $"{firstNames[index % firstNames.Length]} {lastNames[index / firstNames.Length]}", email,
            index % 10 < 7 ? "Green" : index % 10 < 9 ? "Yellow" : "Red", address.Address,
            address.Latitude, address.Longitude, address.VerifiedAt, "High", address.SourceId,
            address.SourceAddress, address.Organization, address.State,
            $"https://api.fdic.gov/banks/locations?filters=UNINUM%3A{address.SourceId}&format=json");
    }).ToList();
}

sealed record VerifiedAddress(string SourceId, string SourceAddress, string Organization, string State,
    string Address, double Latitude, double Longitude, DateTimeOffset VerifiedAt);

sealed record SeedRecord(Guid Id, string DisplayName, string Email, string Status, string Address,
    double Latitude, double Longitude, DateTimeOffset VerifiedAt, string Confidence, string SourceId,
    string SourceAddress, string Organization, string State, string SourceUrl);