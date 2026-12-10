using Irma.Api.Data;
using Irma.Api.Features.Geocoding;
using Irma.Api.Features.Maps;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Testcontainers.MsSql;

namespace Irma.Api.Tests.Integration;

public sealed record TestUser(Guid Oid, string Name, string Email, string Roles)
{
    public static TestUser User(string name = "Test User", string email = "user@example.test") =>
        new(Guid.NewGuid(), name, email, "User");

    public static TestUser Admin(string name = "Test Admin", string email = "admin@example.test") =>
        new(Guid.NewGuid(), name, email, "Administrator");

    public static TestUser NoRole(string name = "No Role", string email = "norole@example.test") =>
        new(Guid.NewGuid(), name, email, string.Empty);
}

/// <summary>
/// One SQL Server container and one API host shared by all integration tests.
/// </summary>
public sealed class ApiFixture : IAsyncLifetime
{
    private readonly MsSqlContainer _sql = new MsSqlBuilder("mcr.microsoft.com/mssql/server:2022-latest").Build();
    private TestApiFactory? _factory;

    /// <summary>Stands in for Azure Maps; tests queue outcomes and inspect calls.</summary>
    public FakeGeocoder Geocoder { get; } = new();

    /// <summary>Stands in for Azure Maps tile rendering.</summary>
    public FakeMapTileSource MapTiles { get; } = new();

    /// <summary>The API's clock: system time unless a test pins it.</summary>
    public AdjustableTimeProvider Clock { get; } = new();

    public async Task InitializeAsync()
    {
        await _sql.StartAsync();
        var connectionString = new SqlConnectionStringBuilder(_sql.GetConnectionString())
        {
            InitialCatalog = "irma",
        }.ConnectionString;

        _factory = new TestApiFactory(connectionString, Geocoder, MapTiles, Clock);
        await WithDbAsync(db => db.Database.MigrateAsync());
    }

    public async Task DisposeAsync()
    {
        if (_factory is not null)
        {
            await _factory.DisposeAsync();
        }

        await _sql.DisposeAsync();
    }

    /// <summary>The API host's services (for inspecting endpoints and resolving the database).</summary>
    public IServiceProvider Services => _factory!.Services;

    /// <summary>Creates a client; with no user the request is unauthenticated.</summary>
    public HttpClient CreateClient(TestUser? user = null)
    {
        var client = _factory!.CreateClient();
        if (user is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Oid", user.Oid.ToString());
            client.DefaultRequestHeaders.Add("X-Test-Name", user.Name);
            client.DefaultRequestHeaders.Add("X-Test-Email", user.Email);
            client.DefaultRequestHeaders.Add("X-Test-Roles", user.Roles);
        }

        return client;
    }

    /// <summary>Creates a client for a second API host that uses the same database with extra configuration.</summary>
    public HttpClient CreateClient(TestUser? user, IReadOnlyDictionary<string, string?> settings)
    {
        var client = _factory!.WithWebHostBuilder(builder =>
        {
            foreach (var (key, value) in settings)
            {
                builder.UseSetting(key, value);
            }
        }).CreateClient();
        if (user is not null)
        {
            client.DefaultRequestHeaders.Add("X-Test-Oid", user.Oid.ToString());
            client.DefaultRequestHeaders.Add("X-Test-Name", user.Name);
            client.DefaultRequestHeaders.Add("X-Test-Email", user.Email);
            client.DefaultRequestHeaders.Add("X-Test-Roles", user.Roles);
        }

        return client;
    }

    public async Task WithDbAsync(Func<IrmaDbContext, Task> action)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        await action(scope.ServiceProvider.GetRequiredService<IrmaDbContext>());
    }

    public async Task<T> WithDbAsync<T>(Func<IrmaDbContext, Task<T>> action)
    {
        await using var scope = _factory!.Services.CreateAsyncScope();
        return await action(scope.ServiceProvider.GetRequiredService<IrmaDbContext>());
    }

    public Task ResetAsync()
    {
        Geocoder.Reset();
        MapTiles.Reset();
        Clock.Reset();
        return WithDbAsync(async db =>
        {
            await db.StatusChanges.ExecuteDeleteAsync();
            await db.Events.ExecuteDeleteAsync();
            await db.People.ExecuteDeleteAsync();
        });
    }

    private sealed class TestApiFactory(
        string connectionString, FakeGeocoder geocoder, FakeMapTileSource mapTiles, AdjustableTimeProvider clock)
        : WebApplicationFactory<Program>
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Testing");
            builder.UseSetting("ConnectionStrings:irma", connectionString);
            builder.UseSetting("AzureAd:Instance", "https://login.microsoftonline.com/");
            builder.UseSetting("AzureAd:TenantId", "00000000-0000-0000-0000-000000000000");
            builder.UseSetting("AzureAd:ClientId", "00000000-0000-0000-0000-000000000001");

            builder.ConfigureServices(services =>
            {
                services.RemoveAll<IGeocoder>();
                services.AddSingleton<IGeocoder>(geocoder);
                services.RemoveAll<IMapTileSource>();
                services.AddSingleton<IMapTileSource>(mapTiles);
                services.RemoveAll<TimeProvider>();
                services.AddSingleton<TimeProvider>(clock);
                services.AddAuthentication()
                    .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
                services.PostConfigure<AuthenticationOptions>(o =>
                {
                    o.DefaultScheme = TestAuthHandler.SchemeName;
                    o.DefaultAuthenticateScheme = TestAuthHandler.SchemeName;
                    o.DefaultChallengeScheme = TestAuthHandler.SchemeName;
                });
            });
        }
    }
}

[CollectionDefinition(Name)]
public sealed class ApiCollection : ICollectionFixture<ApiFixture>
{
    public const string Name = "Api";
}

/// <summary>Base class: every test starts from an empty database.</summary>
[Collection(ApiCollection.Name)]
public abstract class ApiTestBase(ApiFixture api) : IAsyncLifetime
{
    protected ApiFixture Api { get; } = api;

    public Task InitializeAsync() => Api.ResetAsync();

    public Task DisposeAsync() => Task.CompletedTask;
}
