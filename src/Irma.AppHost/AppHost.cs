var builder = DistributedApplication.CreateBuilder(args);

// Local orchestration only. Entra ID settings come from AppHost user secrets
// (Parameters:entra-tenant-id, ...); none are committed. Deployment to Azure is described in infra/.
var tenantId = builder.AddParameter("entra-tenant-id");
var apiClientId = builder.AddParameter("entra-api-client-id");
var webClientId = builder.AddParameter("entra-web-client-id");
var apiScope = builder.AddParameter("entra-api-scope");

// Sign-in host: commercial by default; the setup script stores https://login.microsoftonline.us for Azure Government.
var authorityHost = (builder.Configuration["Parameters:entra-authority-host"] ?? "https://login.microsoftonline.com").TrimEnd('/');

// Azure Maps geocoding for person addresses. Optional: without a client ID the API returns 503 for address lookups.
// The API signs in to Azure Maps with the developer's Azure account locally; no key is stored.
var mapsClientId = builder.Configuration["Parameters:azure-maps-client-id"] ?? "";
var mapsEndpoint = (builder.Configuration["Parameters:azure-maps-endpoint"] ?? "https://atlas.microsoft.com").TrimEnd('/');

// The Azure CLI cannot get Azure Maps tokens, so local runs can sign in as a dev-only service principal
// (user secrets, never committed). Without it the API falls back to the default credential chain.
var mapsDevTenant = builder.Configuration["Parameters:azure-maps-dev-tenant-id"];
var mapsDevClient = builder.Configuration["Parameters:azure-maps-dev-client-id"];
var mapsDevSecret = builder.Configuration["Parameters:azure-maps-dev-client-secret"];
var useMapsDevPrincipal = !string.IsNullOrWhiteSpace(mapsDevTenant) && !string.IsNullOrWhiteSpace(mapsDevClient)
    && !string.IsNullOrWhiteSpace(mapsDevSecret);

// Local database: a SQL Server container with a generated password and a persistent volume.
var db = builder.AddSqlServer("sql")
    .WithDataVolume()
    .WithLifetime(ContainerLifetime.Persistent)
    .AddDatabase("irma");

var api = builder.AddDotnetProject("api", "../Irma.Api/Irma.Api.csproj")
    .WithReference(db)
    .WaitFor(db)
    .WithEnvironment("AzureAd__Instance", authorityHost + "/")
    .WithEnvironment("AzureAd__TenantId", tenantId)
    .WithEnvironment("AzureAd__ClientId", apiClientId)
    .WithEnvironment("AzureMaps__ClientId", mapsClientId)
    .WithEnvironment("AzureMaps__Endpoint", mapsEndpoint)
    .WithHttpHealthCheck("/health");

if (useMapsDevPrincipal)
{
    api.WithEnvironment("AZURE_TENANT_ID", mapsDevTenant!)
        .WithEnvironment("AZURE_CLIENT_ID", mapsDevClient!)
        .WithEnvironment("AZURE_CLIENT_SECRET", mapsDevSecret!);
}

// Vite serves the web app and proxies /api to the API, matching the nginx container used when deployed.
// The port is fixed so the Entra SPA registration can list one stable redirect URI (http://localhost:5173/).
builder.AddViteApp("web", "../Irma.Web")
    .WithEndpoint("http", endpoint =>
    {
        endpoint.Port = 5173;
        endpoint.IsProxied = false;
    })
    .WithReference(api)
    .WaitFor(api)
    .WithEnvironment("AUTHORITY_HOST", authorityHost)
    .WithEnvironment("TENANT_ID", tenantId)
    .WithEnvironment("CLIENT_ID", webClientId)
    .WithEnvironment("API_SCOPE", apiScope);

builder.Build().Run();
