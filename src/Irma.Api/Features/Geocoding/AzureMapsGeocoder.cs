using System.Net.Http.Headers;
using Azure.Core;
using Azure.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Options;

namespace Irma.Api.Features.Geocoding;

public sealed partial class AzureMapsGeocoder(
    HttpClient http,
    TokenCredential credential,
    IOptions<AzureMapsOptions> options,
    ILogger<AzureMapsGeocoder> logger) : IGeocoder
{
    private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(5);

    public async Task<GeocodeOutcome> GeocodeAsync(string address, CancellationToken ct)
    {
        var settings = options.Value;
        if (string.IsNullOrWhiteSpace(settings.ClientId))
        {
            LogUnavailable("not configured", null);
            return new GeocodeOutcome.Unavailable();
        }

        // The deadline covers token acquisition and every retry made by the HTTP client's resilience handler.
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(Deadline);

        try
        {
            var token = await credential.GetTokenAsync(new TokenRequestContext([settings.TokenScope]), timeout.Token);

            var uri = QueryHelpers.AddQueryString(
                $"{settings.Endpoint.TrimEnd('/')}/geocode",
                new Dictionary<string, string?>
                {
                    ["api-version"] = settings.ApiVersion,
                    ["top"] = "5",
                    ["query"] = address,
                });

            using var request = new HttpRequestMessage(HttpMethod.Get, uri);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
            request.Headers.Add("x-ms-client-id", settings.ClientId);

            using var response = await http.SendAsync(request, timeout.Token);
            var requestId = response.Headers.TryGetValues("x-ms-request-id", out var ids) ? ids.FirstOrDefault() : null;
            if (!response.IsSuccessStatusCode)
            {
                LogUnavailable($"status {(int)response.StatusCode}", requestId);
                return new GeocodeOutcome.Unavailable();
            }

            var outcome = AddressMatchRules.Interpret(await response.Content.ReadAsStringAsync(timeout.Token));
            LogOutcome(outcome.GetType().Name, requestId);
            return outcome;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex) when (ex is OperationCanceledException or HttpRequestException or AuthenticationFailedException)
        {
            LogUnavailable(ex.GetType().Name, null);
            return new GeocodeOutcome.Unavailable();
        }
    }

    // Addresses and coordinates are personal data: only outcome categories and the service request ID are logged.
    [LoggerMessage(Level = LogLevel.Information, Message = "Address lookup finished: {Outcome} (request {RequestId})")]
    private partial void LogOutcome(string outcome, string? requestId);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Address lookup unavailable: {Reason} (request {RequestId})")]
    private partial void LogUnavailable(string reason, string? requestId);
}
