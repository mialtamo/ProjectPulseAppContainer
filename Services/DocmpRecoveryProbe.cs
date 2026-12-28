using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ProjectPulse.Processor.Options;

namespace ProjectPulse.Processor.Services;

public sealed class DocmpRecoveryProbe(
    IHttpClientFactory httpClientFactory,
    IAuthHeaderProvider authHeaderProvider,
    IOptions<ClaimProcessorOptions> options,
    ILogger<DocmpRecoveryProbe> logger)
{
    public static bool Enabled =>
        !bool.TryParse(Environment.GetEnvironmentVariable("DOCMP_RECOVERY_PROBE_ENABLED"), out var enabled) || enabled;
    public static bool Configured => Enabled &&
        !string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("DOCMP_RECOVERY_PROBE_PAYLOAD"));

    public static bool HasUnavailableMarker(HttpResponseMessage response) =>
        response.Headers.TryGetValues("x-pulse-backend-status", out var values) &&
        values.Any(value => value.Trim().Equals("UNAVAILABLE", StringComparison.OrdinalIgnoreCase));

    public static bool HasValidResponseToken(HttpResponseMessage response, ClaimProcessorOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.ApimResponseToken) ||
            !response.Headers.TryGetValues(settings.ApimResponseHeaderName, out var values)) return false;
        var actual = values.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(actual)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(settings.ApimResponseToken), Encoding.UTF8.GetBytes(actual));
    }

    public static bool MatchesExpectedResponse(string body, string expectedCode, int expectedStatus)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("errorCode", out var code) && code.ValueKind == JsonValueKind.String &&
                string.Equals(code.GetString(), expectedCode, StringComparison.OrdinalIgnoreCase) &&
                root.TryGetProperty("status", out var status) && status.ValueKind == JsonValueKind.Number &&
                status.TryGetInt32(out var value) && value == expectedStatus;
        }
        catch (JsonException) { return false; }
    }

    public static bool IsExpectedRecovery(HttpResponseMessage response, string body,
        ClaimProcessorOptions settings, string expectedCode, int expectedStatus) =>
        (int)response.StatusCode is >= 200 and < 500 &&
        HasValidResponseToken(response, settings) && !HasUnavailableMarker(response) &&
        MatchesExpectedResponse(body, expectedCode, expectedStatus);

    public async Task<bool> CheckAsync(CancellationToken cancellationToken)
    {
        if (!Configured)
        {
            logger.LogWarning("DOCMP recovery probe is disabled or DOCMP_RECOVERY_PROBE_PAYLOAD is missing. Confirmed DOCMP outage remains latched.");
            return false;
        }

        var payload = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_PROBE_PAYLOAD")!;
        var expectedCode = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_ERROR_CODE") ?? "ACC-NOTF-001";
        var configuredStatus = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_STATUS");
        var expectedStatus = 404;
        if (string.IsNullOrWhiteSpace(expectedCode) ||
            (configuredStatus is not null && (!int.TryParse(configuredStatus, out expectedStatus) || expectedStatus is < 400 or > 499)))
        {
            logger.LogError("DOCMP recovery probe expected error code/status configuration is invalid.");
            return false;
        }

        try
        {
            using var json = JsonDocument.Parse(payload);
            if (json.RootElement.ValueKind != JsonValueKind.Object)
            {
                logger.LogError("DOCMP recovery probe payload must be a JSON object.");
                return false;
            }
        }
        catch (JsonException)
        {
            logger.LogError("DOCMP_RECOVERY_PROBE_PAYLOAD is invalid JSON.");
            return false;
        }

        var settings = options.Value;
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(settings.ApimRequestTimeoutSeconds, 1, 45)));
            var client = httpClientFactory.CreateClient("Apim");
            using var request = new HttpRequestMessage(HttpMethod.Post, EndpointUri.Combine(client.BaseAddress!, settings.ApimAdjudicationPath))
            {
                Content = new StringContent(payload, Encoding.UTF8, "application/json")
            };
            request.Headers.TryAddWithoutValidation("X-Correlation-ID", Guid.NewGuid().ToString());
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));
            if (settings.IsApimAuthenticationEnabled())
                await authHeaderProvider.ApplyBearerTokenAsync(request, settings.ApimScope, timeout.Token);
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            // HTTP 200 and HTTP 404 may both carry the expected DOCMP JSON. Never treat HTTP 200 alone as recovery.
            var healthy = IsExpectedRecovery(response, body, settings, expectedCode, expectedStatus);
            logger.LogInformation("DOCMP synthetic recovery probe. ExpectedJsonMatched={Healthy} TransportStatus={Status}", healthy, (int)response.StatusCode);
            return healthy;
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Do not include the synthetic payload, response body or exception message in telemetry.
            logger.LogWarning("DOCMP synthetic recovery probe failed. ErrorType={ErrorType}", ex.GetType().Name);
            return false;
        }
    }
}
