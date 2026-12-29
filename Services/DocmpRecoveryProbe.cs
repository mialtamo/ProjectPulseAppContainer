using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Options;
using ProjectPulse.Processor.Options;

namespace ProjectPulse.Processor.Services;

public sealed record DocmpProbeConfiguration(
    bool Enabled, bool PayloadPresent, bool Ready, string Reason, string ExpectedErrorCode, int ExpectedStatus);

public sealed record DocmpProbeResult(
    bool Healthy, string Reason, int TransportStatus, string? ErrorCode, int? JsonStatus,
    bool ResponseTokenPresent, bool ResponseTokenValid, bool UnavailableMarker);

public sealed class DocmpRecoveryProbe(
    IHttpClientFactory httpClientFactory,
    IAuthHeaderProvider authHeaderProvider,
    IOptions<ClaimProcessorOptions> options,
    ILogger<DocmpRecoveryProbe> logger)
{
    public static bool Enabled =>
        !bool.TryParse(Environment.GetEnvironmentVariable("DOCMP_RECOVERY_PROBE_ENABLED"), out var enabled) || enabled;
    public static bool Configured => InspectConfiguration().Ready;

    public static DocmpProbeConfiguration InspectConfiguration()
    {
        var rawEnabled = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_PROBE_ENABLED");
        var enabled = Enabled;
        var payload = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_PROBE_PAYLOAD");
        var present = !string.IsNullOrWhiteSpace(payload);
        var expectedCode = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_ERROR_CODE") ?? "ACC-NOTF-001";
        var rawStatus = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_STATUS");
        var expectedStatus = 404;
        var validStatus = rawStatus is null || (int.TryParse(rawStatus, out expectedStatus) && expectedStatus is >= 400 and <= 499);
        var safeCode = SafeCode(expectedCode) ?? "(invalid)";
        DocmpProbeConfiguration Result(bool ready, string reason) =>
            new(enabled, present, ready, reason, safeCode, validStatus ? expectedStatus : 0);

        if (!string.IsNullOrWhiteSpace(rawEnabled) && !bool.TryParse(rawEnabled, out _)) return Result(false, "InvalidProbeEnabledSetting");
        if (!enabled) return Result(false, "ProbeDisabled");
        if (!present) return Result(false, "ProbePayloadMissing");
        if (safeCode == "(invalid)" || !validStatus) return Result(false, "InvalidExpectedResponseConfiguration");
        try
        {
            using var json = JsonDocument.Parse(payload!);
            if (json.RootElement.ValueKind != JsonValueKind.Object) return Result(false, "ProbePayloadNotJsonObject");
        }
        catch (JsonException) { return Result(false, "ProbePayloadInvalidJson"); }
        return Result(true, "Configured");
    }

    public static bool HasUnavailableMarker(HttpResponseMessage response) =>
        response.Headers.TryGetValues("x-pulse-backend-status", out var values) &&
        values.Any(value => value.Trim().Equals("UNAVAILABLE", StringComparison.OrdinalIgnoreCase));

    public static bool HasValidResponseToken(HttpResponseMessage response, ClaimProcessorOptions settings)
    {
        if (string.IsNullOrWhiteSpace(settings.ApimResponseToken) ||
            string.IsNullOrWhiteSpace(settings.ApimResponseHeaderName) ||
            !response.Headers.TryGetValues(settings.ApimResponseHeaderName, out var values)) return false;
        var actual = values.FirstOrDefault();
        if (string.IsNullOrWhiteSpace(actual)) return false;
        return CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(settings.ApimResponseToken), Encoding.UTF8.GetBytes(actual));
    }

    // Report only bounded error-code identifiers, never values from the response message/errors array,
    // patient IDs from payload fields, token values or the raw response body in ordinary logs.
    private static string? SafeCode(string? code) =>
        code is { Length: > 0 and <= 80 } &&
        code.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_' or '.') ? code : null;

    private static (string Reason, string? ErrorCode, int? Status) InspectBody(string body, string expectedCode, int expectedStatus)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object) return ("ResponseNotJsonObject", null, null);
            var hasCode = root.TryGetProperty("errorCode", out var code) && code.ValueKind == JsonValueKind.String;
            var codeValue = hasCode ? code.GetString() : null;
            var codeForLogs = SafeCode(codeValue);
            int? statusValue = root.TryGetProperty("status", out var status) &&
                status.ValueKind == JsonValueKind.Number && status.TryGetInt32(out var numericStatus) ? numericStatus : null;
            if (!hasCode) return ("JsonErrorCodeMissingOrInvalid", codeForLogs, statusValue);
            if (statusValue is null) return ("JsonStatusMissingOrNotNumeric", codeForLogs, statusValue);
            if (!string.Equals(codeValue, expectedCode, StringComparison.OrdinalIgnoreCase))
                return ("UnexpectedJsonErrorCode", codeForLogs, statusValue);
            if (statusValue != expectedStatus) return ("UnexpectedJsonStatus", codeForLogs, statusValue);
            return ("ExpectedJsonResponse", codeForLogs, statusValue);
        }
        catch (JsonException) { return ("ResponseInvalidJson", null, null); }
    }

    public static bool MatchesExpectedResponse(string body, string expectedCode, int expectedStatus) =>
        InspectBody(body, expectedCode, expectedStatus).Reason == "ExpectedJsonResponse";

    public static DocmpProbeResult EvaluateResponse(HttpResponseMessage response, string body,
        ClaimProcessorOptions settings, string expectedCode, int expectedStatus)
    {
        var (bodyReason, code, status) = InspectBody(body, expectedCode, expectedStatus);
        var http = (int)response.StatusCode;
        var tokenPresent = !string.IsNullOrWhiteSpace(settings.ApimResponseHeaderName) &&
            response.Headers.TryGetValues(settings.ApimResponseHeaderName, out var values) &&
            values.Any(value => !string.IsNullOrWhiteSpace(value));
        var tokenValid = HasValidResponseToken(response, settings);
        var unavailable = HasUnavailableMarker(response);
        var reason = unavailable ? "BackendUnavailableMarker"
            : http is < 200 or >= 500 ? "TransportNotEligible"
            : !tokenPresent ? "MissingResponseToken"
            : !tokenValid ? "ResponseTokenMismatch"
            : bodyReason;
        return new(reason == "ExpectedJsonResponse", reason, http, code, status, tokenPresent, tokenValid, unavailable);
    }

    public static bool IsExpectedRecovery(HttpResponseMessage response, string body,
        ClaimProcessorOptions settings, string expectedCode, int expectedStatus) =>
        EvaluateResponse(response, body, settings, expectedCode, expectedStatus).Healthy;

    public static DocmpProbeCapture GatewayUnavailable(int? gatewayStatus)
    {
        var configuration = InspectConfiguration();
        var now = DateTimeOffset.UtcNow;
        return new(new(Guid.NewGuid().ToString(), now, now, null, false, configuration.ExpectedErrorCode,
            configuration.ExpectedStatus, null, "GatewayUnhealthy", null, null, false, false, false, false, gatewayStatus), null, null);
    }

    public async Task<DocmpProbeCapture> CheckAsync(CancellationToken cancellationToken)
    {
        var configuration = InspectConfiguration();
        var started = DateTimeOffset.UtcNow;
        var correlationId = Guid.NewGuid().ToString();
        string? endpoint = null;
        bool postAttempted = false;
        int? httpStatus = null;
        var sent = new DocmpProbeBody(null, false, false);
        var received = new DocmpProbeBody(null, false, false);

        DocmpProbeCapture Capture(string reason, DocmpProbeResult? result = null, string? errorType = null) =>
            new(new DocmpProbeAttempt(correlationId, started, DateTimeOffset.UtcNow, endpoint, postAttempted,
                configuration.ExpectedErrorCode, configuration.ExpectedStatus, result, reason, httpStatus,
                errorType, sent.Truncated, received.Truncated, sent.Redacted, received.Redacted),
                sent.Text, received.Text);

        if (!configuration.Ready)
        {
            logger.LogWarning("DOCMP recovery probe not sent. Reason={Reason} Enabled={Enabled} PayloadPresent={PayloadPresent}. Confirmed DOCMP outage remains latched.",
                configuration.Reason, configuration.Enabled, configuration.PayloadPresent);
            return Capture(configuration.Reason);
        }

        var payload = Environment.GetEnvironmentVariable("DOCMP_RECOVERY_PROBE_PAYLOAD")!;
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
            endpoint = request.RequestUri!.GetLeftPart(UriPartial.Path);
            request.Headers.TryAddWithoutValidation("X-Correlation-ID", correlationId);
            request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));
            logger.LogInformation("DOCMP synthetic recovery probe preparing POST. Endpoint={Endpoint} CorrelationId={CorrelationId} ExpectedErrorCode={ExpectedErrorCode} ExpectedJsonStatus={ExpectedStatus} AuthEnabled={AuthEnabled}",
                endpoint, correlationId, configuration.ExpectedErrorCode, configuration.ExpectedStatus, settings.IsApimAuthenticationEnabled());
            if (settings.IsApimAuthenticationEnabled())
                await authHeaderProvider.ApplyBearerTokenAsync(request, settings.ApimScope, timeout.Token);
            logger.LogInformation("DOCMP synthetic recovery probe sending POST. BearerAttached={BearerAttached}",
                request.Headers.Authorization is not null);

            var secrets = new List<string?> { settings.ApimResponseToken, request.Headers.Authorization?.Parameter, settings.XApiKey };
            sent = DocmpProbeBody.Capture(payload, secrets);
            postAttempted = true;
            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            httpStatus = (int)response.StatusCode;
            if (!string.IsNullOrWhiteSpace(settings.ApimResponseHeaderName) &&
                response.Headers.TryGetValues(settings.ApimResponseHeaderName, out var responseTokens))
                secrets.AddRange(responseTokens);
            var body = await response.Content.ReadAsStringAsync(timeout.Token);
            received = DocmpProbeBody.Capture(body, secrets);
            var result = EvaluateResponse(response, body, settings, configuration.ExpectedErrorCode, configuration.ExpectedStatus);
            logger.Log(result.Healthy ? LogLevel.Information : LogLevel.Warning,
                "DOCMP synthetic recovery probe completed. CorrelationId={CorrelationId} Healthy={Healthy} Reason={Reason} TransportStatus={TransportStatus} JsonErrorCode={JsonErrorCode} JsonStatus={JsonStatus} ResponseTokenPresent={TokenPresent} ResponseTokenValid={TokenValid} BackendUnavailableMarker={UnavailableMarker}",
                correlationId, result.Healthy, result.Reason, result.TransportStatus, result.ErrorCode ?? "(missing or unrecognized)",
                result.JsonStatus, result.ResponseTokenPresent, result.ResponseTokenValid, result.UnavailableMarker);
            return Capture(result.Reason, result);
        }
        catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
        {
            // Never include body or exception message in console/telemetry.
            logger.LogWarning("DOCMP synthetic recovery probe failed. CorrelationId={CorrelationId} PostAttempted={PostAttempted} TransportStatus={TransportStatus} ErrorType={ErrorType}",
                correlationId, postAttempted, httpStatus, ex.GetType().Name);
            return Capture(httpStatus.HasValue ? "ResponseBodyReadFailed" : "ProbeRequestFailed", errorType: ex.GetType().Name);
        }
    }
}
