using System.Text.Json.Serialization;
using Azure.Core;
using Azure.Identity;
using FluentValidation;
using Irma.Api.Data;
using Irma.Api.Endpoints;
using Irma.Api.Features.Freshness;
using Irma.Api.Features.Geocoding;
using Irma.Api.Features.Maps;
using Irma.Api.Security;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.EntityFrameworkCore;
using Microsoft.Identity.Web;

var builder = WebApplication.CreateBuilder(args);

builder.AddServiceDefaults();

// Personnel payloads are tiny; cap request bodies well below Kestrel's 30 MB default.
builder.WebHost.ConfigureKestrel(options => options.Limits.MaxRequestBodySize = 1_048_576);

builder.Services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
    .AddMicrosoftIdentityWebApi(builder.Configuration.GetSection("AzureAd"));
builder.Services.AddAuthorization(options => options.AddIrmaPolicies());
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<CurrentUser>();
builder.Services.AddSingleton(TimeProvider.System);

builder.Services.AddDbContext<IrmaDbContext>(options =>
    options.UseSqlServer(
        builder.Configuration.GetConnectionString("irma"),
        sql => sql.UseNetTopologySuite()));

builder.Services.AddValidatorsFromAssemblyContaining<Program>();

builder.Services.AddOptions<StatusFreshnessOptions>()
    .BindConfiguration(StatusFreshnessOptions.SectionName)
    .ValidateDataAnnotations()
    .ValidateOnStart();

// Azure Maps is called with the API's own Entra identity (managed identity in Azure, developer sign-in locally).
builder.Services.Configure<AzureMapsOptions>(builder.Configuration.GetSection(AzureMapsOptions.SectionName));
builder.Services.AddSingleton<TokenCredential>(_ =>
{
    // Sign-in host follows the cloud the API is configured for (login.microsoftonline.us in Azure Government).
    var options = new DefaultAzureCredentialOptions();
    if (Uri.TryCreate(builder.Configuration["AzureAd:Instance"], UriKind.Absolute, out var authority))
    {
        options.AuthorityHost = authority;
    }

    return new DefaultAzureCredential(options);
});
builder.Services.AddHttpClient<IGeocoder, AzureMapsGeocoder>();
builder.Services.AddHttpClient<IMapTileSource, AzureMapsTileSource>();
builder.Services.AddProblemDetails();
builder.Services.AddOpenApi();
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));

var allowedOrigins = builder.Configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
builder.Services.AddCors(options => options.AddDefaultPolicy(policy =>
{
    if (allowedOrigins.Length > 0)
    {
        policy.WithOrigins(allowedOrigins).AllowAnyHeader().AllowAnyMethod();
    }
}));

var app = builder.Build();

// Local development only: the Aspire SQL container starts empty. Shared environments use the migration bundle.
if (app.Environment.IsDevelopment())
{
    await using var scope = app.Services.CreateAsyncScope();
    await scope.ServiceProvider.GetRequiredService<IrmaDbContext>().Database.MigrateAsync();
}

app.UseExceptionHandler();
app.UseStatusCodePages();

// Personnel data is sensitive: never cache API responses and never let browsers sniff content types.
app.Use(async (context, next) =>
{
    if (context.Request.Path.StartsWithSegments("/api"))
    {
        // Base-map tiles hold no personal data; the tile endpoint sets its own cache header on success.
        var isTile = context.Request.Path.StartsWithSegments("/api/v1/maps/tiles");
        context.Response.OnStarting(() =>
        {
            if (!isTile || context.Response.StatusCode != StatusCodes.Status200OK)
            {
                context.Response.Headers.CacheControl = "no-store";
            }

            context.Response.Headers.XContentTypeOptions = "nosniff";
            return Task.CompletedTask;
        });
    }

    await next();
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi().AllowAnonymous();
}

app.UseCors();
app.UseAuthentication();
app.UseAuthorization();

app.MapDefaultEndpoints();

var api = app.MapGroup("/api/v1").RequireAuthorization(Policies.UserOrAdministrator);
api.MapMe();
api.MapPersonnel();
api.MapDashboard();
api.MapEvents();
api.MapMaps();

app.Run();

public partial class Program;
