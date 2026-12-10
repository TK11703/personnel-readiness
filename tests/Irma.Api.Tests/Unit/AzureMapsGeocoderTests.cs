using System.Net;
using System.Text;
using Azure.Core;
using Azure.Identity;
using Irma.Api.Features;
using Irma.Api.Features.Geocoding;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Irma.Api.Tests.Unit;

public class AzureMapsGeocoderTests
{
    private const string SingleResponse = """
        {"type":"FeatureCollection","features":[{"type":"Feature","properties":{"address":{"formattedAddress":"1 Main St, Town, ST 12345"},"type":"Address","confidence":"High","matchCodes":["Good"]},"geometry":{"type":"Point","coordinates":[-75.5,40.25]}}]}
        """;

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public List<HttpRequestMessage> Requests { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Requests.Add(request);
            return Task.FromResult(respond(request));
        }
    }

    private sealed class ThrowingHandler(Exception exception) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw exception;
    }

    private sealed class FakeCredential(Exception? failure = null) : TokenCredential
    {
        public string[] Scopes { get; private set; } = [];

        public override AccessToken GetToken(TokenRequestContext requestContext, CancellationToken cancellationToken) =>
            GetTokenAsync(requestContext, cancellationToken).GetAwaiter().GetResult();

        public override ValueTask<AccessToken> GetTokenAsync(TokenRequestContext requestContext, CancellationToken cancellationToken)
        {
            Scopes = requestContext.Scopes;
            return failure is null
                ? ValueTask.FromResult(new AccessToken("test-token", DateTimeOffset.UtcNow.AddHours(1)))
                : throw failure;
        }
    }

    private sealed class CapturingLogger : ILogger<AzureMapsGeocoder>
    {
        public List<string> Messages { get; } = [];

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            Messages.Add(formatter(state, exception));
            if (exception is not null)
            {
                Messages.Add(exception.ToString());
            }
        }
    }

    private static readonly AzureMapsOptions DefaultOptions = new()
    {
        Endpoint = "https://atlas.test",
        TokenScope = "https://atlas.test/.default",
        ApiVersion = "2025-01-01",
        ClientId = "maps-client-id",
    };

    private static AzureMapsGeocoder Create(
        HttpMessageHandler handler, FakeCredential? credential = null, AzureMapsOptions? options = null, ILogger<AzureMapsGeocoder>? logger = null) =>
        new(new HttpClient(handler), credential ?? new FakeCredential(), Microsoft.Extensions.Options.Options.Create(options ?? DefaultOptions),
            logger ?? NullLogger<AzureMapsGeocoder>.Instance);

    private static HttpResponseMessage Json(string body) =>
        new(HttpStatusCode.OK) { Content = new StringContent(body, Encoding.UTF8, "application/geo+json") };

    [Fact]
    public async Task Sends_the_documented_request_with_entra_authorization()
    {
        var handler = new StubHandler(_ => Json(SingleResponse));
        var credential = new FakeCredential();

        var outcome = await Create(handler, credential).GeocodeAsync("1 Main St & Co, Town", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(HttpMethod.Get, request.Method);
        Assert.Equal("https://atlas.test/geocode", request.RequestUri!.GetLeftPart(UriPartial.Path));
        var query = QueryHelpers.ParseQuery(request.RequestUri.Query);
        Assert.Equal("2025-01-01", query["api-version"]);
        Assert.Equal("5", query["top"]);
        Assert.Equal("1 Main St & Co, Town", query["query"]);
        Assert.Equal("maps-client-id", request.Headers.GetValues("x-ms-client-id").Single());
        Assert.Equal("Bearer", request.Headers.Authorization!.Scheme);
        Assert.Equal("test-token", request.Headers.Authorization.Parameter);
        Assert.Equal(["https://atlas.test/.default"], credential.Scopes);
        Assert.IsType<GeocodeOutcome.Success>(outcome);
    }

    [Fact]
    public async Task A_trailing_slash_on_the_endpoint_is_tolerated()
    {
        var handler = new StubHandler(_ => Json(SingleResponse));
        var options = new AzureMapsOptions { Endpoint = "https://atlas.test/", TokenScope = DefaultOptions.TokenScope, ApiVersion = DefaultOptions.ApiVersion, ClientId = DefaultOptions.ClientId };

        await Create(handler, options: options).GeocodeAsync("1 Main St", CancellationToken.None);

        Assert.Equal("https://atlas.test/geocode", handler.Requests.Single().RequestUri!.GetLeftPart(UriPartial.Path));
    }

    [Theory]
    [InlineData(HttpStatusCode.InternalServerError)]
    [InlineData(HttpStatusCode.ServiceUnavailable)]
    [InlineData(HttpStatusCode.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden)]
    [InlineData(HttpStatusCode.RequestTimeout)]
    [InlineData(HttpStatusCode.TooManyRequests)]
    [InlineData(HttpStatusCode.BadRequest)]
    public async Task Error_statuses_are_unavailable(HttpStatusCode status)
    {
        var handler = new StubHandler(_ => new HttpResponseMessage(status));

        var outcome = await Create(handler).GeocodeAsync("1 Main St", CancellationToken.None);

        Assert.IsType<GeocodeOutcome.Unavailable>(outcome);
    }

    [Fact]
    public async Task Network_failures_are_unavailable()
    {
        var outcome = await Create(new ThrowingHandler(new HttpRequestException("down"))).GeocodeAsync("1 Main St", CancellationToken.None);

        Assert.IsType<GeocodeOutcome.Unavailable>(outcome);
    }

    [Fact]
    public async Task A_timeout_is_unavailable()
    {
        var outcome = await Create(new ThrowingHandler(new TaskCanceledException("timeout"))).GeocodeAsync("1 Main St", CancellationToken.None);

        Assert.IsType<GeocodeOutcome.Unavailable>(outcome);
    }

    [Fact]
    public async Task Token_failures_are_unavailable()
    {
        var handler = new StubHandler(_ => Json(SingleResponse));
        var credential = new FakeCredential(new CredentialUnavailableException("no credential"));

        var outcome = await Create(handler, credential).GeocodeAsync("1 Main St", CancellationToken.None);

        Assert.IsType<GeocodeOutcome.Unavailable>(outcome);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task A_missing_client_id_is_unavailable_without_calling_the_service()
    {
        var handler = new StubHandler(_ => Json(SingleResponse));
        var options = new AzureMapsOptions { Endpoint = DefaultOptions.Endpoint, TokenScope = DefaultOptions.TokenScope, ApiVersion = DefaultOptions.ApiVersion, ClientId = "" };

        var outcome = await Create(handler, options: options).GeocodeAsync("1 Main St", CancellationToken.None);

        Assert.IsType<GeocodeOutcome.Unavailable>(outcome);
        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task Addresses_and_coordinates_are_never_logged()
    {
        const string secretAddress = "742 Evergreen Terrace, Springfield";
        var logger = new CapturingLogger();

        await Create(new StubHandler(_ => Json(SingleResponse)), logger: logger).GeocodeAsync(secretAddress, CancellationToken.None);
        await Create(new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.InternalServerError)), logger: logger).GeocodeAsync(secretAddress, CancellationToken.None);
        await Create(new ThrowingHandler(new HttpRequestException($"failed for {secretAddress}")), logger: logger).GeocodeAsync(secretAddress, CancellationToken.None);
        await Create(new StubHandler(_ => Json("{ not json")), logger: logger).GeocodeAsync(secretAddress, CancellationToken.None);

        Assert.NotEmpty(logger.Messages);
        Assert.All(logger.Messages, message =>
        {
            Assert.DoesNotContain("Evergreen", message);
            Assert.DoesNotContain("Main St", message);
            Assert.DoesNotContain("40.25", message);
            Assert.DoesNotContain("-75.5", message);
        });
    }

    [Fact]
    public async Task Cancellation_by_the_caller_is_not_swallowed()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            Create(new ThrowingHandler(new TaskCanceledException())).GeocodeAsync("1 Main St", cts.Token));
    }

    [Fact]
    public async Task Successful_responses_go_through_the_match_rules()
    {
        var handler = new StubHandler(_ => Json("""{"type":"FeatureCollection","features":[]}"""));

        var outcome = await Create(handler).GeocodeAsync("nowhere", CancellationToken.None);

        Assert.IsType<GeocodeOutcome.NotFound>(outcome);
        Assert.Equal(new GeoPoint(40.25, -75.5), ((GeocodeOutcome.Success)await Create(new StubHandler(_ => Json(SingleResponse)))
            .GeocodeAsync("1 Main St", CancellationToken.None)).Match.Location);
    }
}
