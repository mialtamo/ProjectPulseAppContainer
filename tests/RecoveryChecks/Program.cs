using System.Collections.Concurrent;
using ProjectPulse.Processor.ContainerApp;
using ProjectPulse.Processor.Models;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Configuration;
using System.Net;
using Microsoft.Extensions.Options;
using ProjectPulse.Processor.Options;
using ProjectPulse.Processor.Services;

const string expectedBody = """{"errorCode":"ACC-NOTF-001","status":404}""";
var options = new ClaimProcessorOptions { ApimResponseToken = "test-token" };
void Check(bool condition, string description)
{
    if (!condition) throw new InvalidOperationException(description);
    Console.WriteLine("PASS: " + description);
}
bool Recovery(HttpStatusCode http, string body, string? token = "test-token", bool unavailable = false)
{
    using var response = new HttpResponseMessage(http);
    if (token is not null) response.Headers.TryAddWithoutValidation(options.ApimResponseHeaderName, token);
    if (unavailable) response.Headers.TryAddWithoutValidation("x-pulse-backend-status", "UNAVAILABLE");
    return DocmpRecoveryProbe.IsExpectedRecovery(response, body, options, "ACC-NOTF-001", 404);
}
Check(Recovery(HttpStatusCode.OK, expectedBody), "HTTP 200 with expected JSON 404 is healthy");
Check(Recovery(HttpStatusCode.NotFound, expectedBody), "HTTP 404 with expected JSON 404 is healthy");
Check(!Recovery(HttpStatusCode.OK, """{"status":200}"""), "HTTP 200 alone is not recovery");
Check(!Recovery(HttpStatusCode.OK, """{"errorCode":"ACC-NOTF-001","status":400}"""), "wrong JSON status is not recovery");
Check(!Recovery(HttpStatusCode.OK, """{"errorCode":"OTHER","status":404}"""), "wrong error code is not recovery");
Check(!Recovery(HttpStatusCode.OK, """{"errorCode":"ACC-NOTF-001","status":"404"}"""), "string JSON status is not recovery");
Check(!Recovery(HttpStatusCode.OK, "<html>OK</html>"), "non-JSON response is not recovery");
Check(!Recovery(HttpStatusCode.OK, expectedBody, null), "missing token is not recovery");
Check(!Recovery(HttpStatusCode.OK, expectedBody, "wrong"), "wrong token is not recovery");
Check(!Recovery(HttpStatusCode.OK, expectedBody, unavailable: true), "unavailable marker overrides JSON");
Check(!Recovery(HttpStatusCode.ServiceUnavailable, expectedBody), "gateway 503 is not recovery");

DocmpProbeResult AnalyzeRecovery(HttpStatusCode http, string body, string? token)
{
    using var response = new HttpResponseMessage(http);
    if (token is not null) response.Headers.TryAddWithoutValidation(options.ApimResponseHeaderName, token);
    return DocmpRecoveryProbe.EvaluateResponse(response, body, options, "ACC-NOTF-001", 404);
}
Check(AnalyzeRecovery(HttpStatusCode.OK, expectedBody, null).Reason == "MissingResponseToken", "diagnostics distinguish missing response token");
Check(AnalyzeRecovery(HttpStatusCode.OK, expectedBody, "wrong").Reason == "ResponseTokenMismatch", "diagnostics distinguish token mismatch");
var mismatch = AnalyzeRecovery(HttpStatusCode.OK, """{"errorCode":"OTHER","status":400}""", "test-token");
Check(mismatch.Reason == "UnexpectedJsonErrorCode" && mismatch.ErrorCode == "OTHER" && mismatch.JsonStatus == 400,
    "diagnostics identify actual JSON code and numeric status without raw body");
Check(AnalyzeRecovery(HttpStatusCode.OK, """{"errorCode":"ACC-NOTF-001","status":"404"}""", "test-token").Reason == "JsonStatusMissingOrNotNumeric",
    "diagnostics distinguish nonnumeric status");
Check(AnalyzeRecovery(HttpStatusCode.OK, """{"errorCode":"ACC-NOTF-001","status":400}""", "test-token").Reason == "UnexpectedJsonStatus",
    "diagnostics distinguish unexpected JSON status");
Check(AnalyzeRecovery(HttpStatusCode.OK, "<html>OK</html>", "test-token").Reason == "ResponseInvalidJson", "diagnostics distinguish malformed response");

Environment.SetEnvironmentVariable("DOCMP_RECOVERY_PROBE_ENABLED", "true");
Environment.SetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_ERROR_CODE", "ACC-NOTF-001");
Environment.SetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_STATUS", "404");
Environment.SetEnvironmentVariable("DOCMP_RECOVERY_PROBE_PAYLOAD", null);
Check(DocmpRecoveryProbe.InspectConfiguration().Reason == "ProbePayloadMissing", "missing payload detected without revealing value");
Environment.SetEnvironmentVariable("DOCMP_RECOVERY_PROBE_PAYLOAD", "{bad-json");
Check(DocmpRecoveryProbe.InspectConfiguration().Reason == "ProbePayloadInvalidJson", "invalid payload detected");
Environment.SetEnvironmentVariable("DOCMP_RECOVERY_PROBE_PAYLOAD", """{"patientIcn":"synthetic-test-only"}""");
Check(DocmpRecoveryProbe.InspectConfiguration().Ready, "synthetic JSON object is ready");
Environment.SetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_STATUS", "200");
Check(!DocmpRecoveryProbe.InspectConfiguration().Ready, "invalid expected status detected");
Environment.SetEnvironmentVariable("DOCMP_RECOVERY_EXPECTED_STATUS", "404");

Environment.SetEnvironmentVariable("APIM_OUTAGE_MODE", "BUFFER_THEN_STOP");
Environment.SetEnvironmentVariable("APIM_OUTAGE_POLL_STOP_SECONDS", "300");
var tracker = new ApimOutageTracker(Options.Create(options));
Check(tracker.Evaluate(false, DateTimeOffset.UtcNow.AddSeconds(-10)).Action == ApimOutageAction.BufferToServiceBus, "initial outage buffers claims");
Check(tracker.Evaluate(false, DateTimeOffset.UtcNow.AddSeconds(-301)).Action == ApimOutageAction.StopPolling, "persisted outage duration suspends polling");
Check(tracker.Evaluate(true).Action == ApimOutageAction.SendToApim, "verified recovery resumes polling");
Environment.SetEnvironmentVariable("APIM_OUTAGE_MODE", "STOP_IMMEDIATELY");
Check(tracker.Evaluate(false).Action == ApimOutageAction.StopPolling, "immediate stop mode");
Environment.SetEnvironmentVariable("APIM_OUTAGE_MODE", "BUFFER_CONTINUOUSLY");
Check(tracker.Evaluate(false, DateTimeOffset.UtcNow.AddHours(-1)).Action == ApimOutageAction.BufferToServiceBus, "continuous buffering mode");

var cappedBody = DocmpProbeBody.Capture(new string('x', DocmpProbeBody.MaxChars + 1), Array.Empty<string>());
Check(cappedBody.Truncated && cappedBody.Text?.Length == DocmpProbeBody.MaxChars, "probe body capture is bounded and identifies truncation");
var redactedBody = DocmpProbeBody.Capture("echo test-token and fake-token", new[] { "test-token", "fake-token" });
Check(redactedBody.Redacted && redactedBody.Text == "echo [REDACTED] and [REDACTED]", "probe bodies redact echoed credential values");
var probePage = ProjectPulse.Processor.Web.UiPages.RequestHistoryPageFor("admin", false, "test", "test", "RTA");
Check(probePage.Contains("DOCMP health probes | Synthetic recovery validation") && probePage.Contains("#ffad66") &&
    probePage.Contains("/requests/docmp-probes/") && probePage.Contains("Sent synthetic request") &&
    probePage.Contains("Received response"), "requests page provides isolated orange DOCMP history and expandable sent/received bodies");
Check(probePage.Contains("Hide DOCMP probes") && probePage.Contains("Show DOCMP probes") &&
    probePage.Contains("aria-controls=\"docmpProbeContent\"") && probePage.Contains("projectPulse.requests.docmpProbesHidden") &&
    probePage.Contains("docmpProbeContent').hidden)return"), "requests page has persistent hide/show and pauses hidden probe refresh");

// Optional integration check against a local Azurite table endpoint. Two independent
// coordinators represent Pulse and Pulse-SB, sharing the same storage and queue.
var testStorage = Environment.GetEnvironmentVariable("PULSE_TEST_STORAGE");
if (!string.IsNullOrWhiteSpace(testStorage))
{
    Environment.SetEnvironmentVariable("RequestHistoryStorageConnectionString", testStorage);
    Environment.SetEnvironmentVariable("DOCMP_RECOVERY_PROBE_SECONDS", "5");
    var sharedOptions = Options.Create(new ClaimProcessorOptions
    {
        RequestHistoryTableName = "PulseRecoveryChecks",
        ServiceBusFullyQualifiedNamespace = "test.servicebus.windows.net",
        ServiceBusQueueName = Guid.NewGuid().ToString("N")
    });
    var pulse = new IntegrationOutageState(sharedOptions,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<IntegrationOutageState>.Instance);
    var pulseSb = new IntegrationOutageState(sharedOptions,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<IntegrationOutageState>.Instance);
    using var testTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(45));
    var ct = testTimeout.Token;
    await Task.WhenAll(pulse.ObserveFailureAsync(true, ct), pulseSb.ObserveFailureAsync(true, ct));
    var firstState = await pulse.GetAsync(ct);
    var secondState = await pulseSb.GetAsync(ct);
    Check(firstState.StorageAvailable && firstState.Active && firstState.RequiresDocmpProbe, "DOCMP marker durably opens an incident");
    Check(firstState.IncidentId == secondState.IncidentId, "both roles share one incident ID");
    Check(firstState.StartedUtc == secondState.StartedUtc, "both roles share the original outage timestamp");
    Check(await pulse.TryTakeWorkAsync(ct, allowNotifications: false) is null, "replica with no notification endpoint cannot reserve initial alert");
    var alerts = await Task.WhenAll(pulse.TryTakeWorkAsync(ct), pulseSb.TryTakeWorkAsync(ct));
    var alert = alerts.Single(x => x is not null)!;
    Check(!alert.IsProbe, "only one initial incident notification lease exists");
    await pulse.CompleteWorkAsync(alert, true, ct);
    Check(await pulseSb.TryTakeWorkAsync(ct) is null, "second role cannot send a duplicate notification");
    await pulseSb.ObserveFailureAsync(false, ct);
    Check((await pulseSb.GetAsync(ct)).RequiresDocmpProbe, "gateway-only observation cannot weaken the DOCMP latch");
    await Task.Delay(TimeSpan.FromSeconds(5.5), ct);
    Check(await pulse.TryTakeWorkAsync(ct, allowNotifications: false, allowDocmpProbe: false) is null,
        "replica with invalid or missing DOCMP configuration cannot reserve confirmed recovery probe");
    var probes = await Task.WhenAll(pulse.TryTakeWorkAsync(ct), pulseSb.TryTakeWorkAsync(ct));
    var recovery = probes.Single(x => x is not null)!;
    Check(recovery.IsProbe, "only one role owns the scheduled recovery probe");
    await pulse.CompleteWorkAsync(recovery, false, ct);
    Check((await pulse.GetAsync(ct)).Active, "unsuccessful probe retains outage");
    await Task.Delay(TimeSpan.FromSeconds(5.5), ct);
    recovery = (await pulseSb.TryTakeWorkAsync(ct))!;
    Check(recovery is not null && recovery.IsProbe, "failed probe schedules another isolated check");
    await pulseSb.CompleteWorkAsync(recovery, true, ct);
    await Task.Delay(TimeSpan.FromSeconds(1.1), ct);
    Check(!(await pulse.GetAsync(ct)).Active, "recovery on one role clears outage for the other");
    await pulse.ObserveFailureAsync(true, ct);
    Check((await pulse.GetAsync(ct)).IncidentId != firstState.IncidentId, "new outage receives a new incident ID");
    Check(await pulse.TryTakeWorkAsync(ct) is { IsProbe: false }, "new incident can notify immediately despite prior hourly cooldown");

    var lateOptions = Options.Create(new ClaimProcessorOptions
    {
        RequestHistoryTableName = "PulseRecoveryChecks",
        ServiceBusFullyQualifiedNamespace = "test.servicebus.windows.net",
        ServiceBusQueueName = Guid.NewGuid().ToString("N")
    });
    var lateReplica = new IntegrationOutageState(lateOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<IntegrationOutageState>.Instance);
    await lateReplica.ObserveFailureAsync(true, ct);
    await Task.Delay(TimeSpan.FromSeconds(5.5), ct);
    Check(await lateReplica.TryTakeWorkAsync(ct) is { IsProbe: false }, "overdue probe cannot take priority over the first unsent alert");

    // Exercise the actual competing recovery worker, configured probe POST, authentication,
    // JSON evaluation, durable recovery commit and other role's observation end to end.
    var workerOptions = Options.Create(new ClaimProcessorOptions
    {
        RequestHistoryTableName = "PulseRecoveryChecks",
        ServiceBusFullyQualifiedNamespace = "test.servicebus.windows.net",
        ServiceBusQueueName = Guid.NewGuid().ToString("N"),
        ApimBaseUrl = "https://apim.example.invalid",
        ApimAdjudicationPath = "/docmp/accumulator/retrieve",
        ApimResponseToken = "test-token",
        ApimScope = "api://fake/.default"
    });
    var workerState = new IntegrationOutageState(workerOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<IntegrationOutageState>.Instance);
    var otherRole = new IntegrationOutageState(workerOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<IntegrationOutageState>.Instance);
    await workerState.ObserveFailureAsync(true, ct);
    using var transport = new RecoverySequenceHandler();
    using var apimClient = new HttpClient(transport) { BaseAddress = new Uri("https://apim.example.invalid/") };
    var factory = new NotificationTestHttpFactory(apimClient);
    var auth = new NotificationTestAuth();
    var probeLogger = new RecoveryTestLogger<DocmpRecoveryProbe>();
    var workerLogger = new RecoveryTestLogger<IntegrationRecoveryWorker>();
    var synthetic = new DocmpRecoveryProbe(factory, auth, workerOptions, probeLogger);
    var noNotifications = new RtaNotificationClient(factory, auth, workerOptions, workerState,
        Microsoft.Extensions.Logging.Abstractions.NullLogger<RtaNotificationClient>.Instance);
    var probeHistory = new DocmpProbeHistoryStore(workerOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<DocmpProbeHistoryStore>.Instance);
    using var worker = new IntegrationRecoveryWorker(workerState, new HealthyGatewayTest(), synthetic, probeHistory, noNotifications,
        new OutboundCircuitBreaker(workerOptions), workerLogger);
    using var workerTimeout = new CancellationTokenSource(TimeSpan.FromSeconds(30));
    var workerCt = workerTimeout.Token;
    await worker.StartAsync(workerCt);
    try
    {
        while (!probeLogger.Messages.Any(l => l.Contains("Reason=UnexpectedJsonStatus")))
            await Task.Delay(100, workerCt);
        Check((await otherRole.GetAsync(workerCt)).Active, "real recovery worker retains outage after unexpected JSON status despite APIM 200");
        while ((await otherRole.GetAsync(workerCt)).Active)
            await Task.Delay(100, workerCt);
        Check(transport.Calls >= 2 && transport.Method == HttpMethod.Post &&
            transport.Endpoint == "https://apim.example.invalid/docmp/accumulator/retrieve" &&
            transport.Bearer == "fake-token" && transport.Body == """{"patientIcn":"synthetic-test-only"}""",
            "real recovery worker sends authenticated isolated POST using configured payload and retrieval route");
        Check(probeLogger.Messages.Any(l => l.Contains("Healthy=True") && l.Contains("JsonStatus=404") && l.Contains("ResponseTokenValid=True")),
            "real recovery probe reports verified JSON status and token");
        while (!workerLogger.Messages.Any(l => l.Contains("Healthy=True") && l.Contains("SharedStateUpdated=True")))
            await Task.Delay(100, workerCt);
        Check(workerLogger.Messages.Any(l => l.Contains("Healthy=True") && l.Contains("SharedStateUpdated=True")),
            "real recovery worker commits verified transition to shared storage");
        Check(!probeLogger.Messages.Any(l => l.Contains("synthetic-test-only") || l.Contains("test-token") || l.Contains("fake-token")),
            "probe diagnostics omit synthetic payload and token values");
        // A fresh store (the other role) reads the same probe diagnostics and exact bodies.
        var reader = new DocmpProbeHistoryStore(workerOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<DocmpProbeHistoryStore>.Instance);
        var history = await reader.ListAsync(workerCt);
        Check(history.Count == 2 && history[0].Attempt.Healthy && !history[1].Attempt.Healthy &&
            history[1].Attempt.TransportStatus == 200 && history[1].Attempt.Result?.JsonStatus == 400 &&
            history[0].Attempt.Result?.JsonStatus == 404 && history[0].SharedStateUpdated,
            "shared synthetic history records both HTTP 200 outcomes, newest first, with actual JSON status and recovery verdict");
        Check(!JsonSerializer.Serialize(history).Contains("synthetic-test-only"),
            "probe list contains only metadata, not request or response bodies");
        var failureDetail = await reader.GetAsync(history[1].Id, workerCt);
        var successDetail = await reader.GetAsync(history[0].Id, workerCt);
        Check(failureDetail?.RequestBody == """{"patientIcn":"synthetic-test-only"}""" &&
            failureDetail.ResponseBody == """{"errorCode":"ACC-NOTF-001","status":400}""" &&
            successDetail?.ResponseBody == """{"errorCode":"ACC-NOTF-001","status":404}""",
            "admin probe detail preserves exact synthetic payload and both response bodies across roles");
        Check(!JsonSerializer.Serialize(successDetail).Contains("test-token"),
            "response credential value is not stored in probe details");
        Check(await reader.GetAsync("invalid-id", workerCt) is null, "invalid probe ID is not read from storage");
        using var failedClient = new HttpClient(new ProbeNoResponseHandler()) { BaseAddress = new Uri("https://apim.example.invalid/") };
        var failedProbe = new DocmpRecoveryProbe(new NotificationTestHttpFactory(failedClient), auth, workerOptions, probeLogger);
        var failedCapture = await failedProbe.CheckAsync(workerCt);
        Check(failedCapture.Attempt.PostAttempted && failedCapture.Attempt.TransportStatus is null &&
            failedCapture.RequestBody == """{"patientIcn":"synthetic-test-only"}""" && failedCapture.ResponseBody is null &&
            failedCapture.Attempt.Reason == "ProbeRequestFailed", "probe retains attempted request with no response following network failure");
        await probeHistory.RecordAsync(history[0].IncidentId, failedCapture, false, workerCt);
        var failedRecord = (await reader.ListAsync(workerCt))[0];
        var noResponse = await reader.GetAsync(failedRecord.Id, workerCt);
        Check(noResponse?.RequestBody == failedCapture.RequestBody && noResponse.ResponseBody is null,
            "history preserves attempted request and missing response without inventing a body");
        var deferred = DocmpRecoveryProbe.GatewayUnavailable(503);
        Check(!deferred.Attempt.PostAttempted && deferred.Attempt.GatewayStatus == 503 &&
            deferred.RequestBody is null && deferred.ResponseBody is null, "unhealthy APIM gateway is distinguished from an actual DOCMP POST");
        var otherQueueHistory = new DocmpProbeHistoryStore(sharedOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<DocmpProbeHistoryStore>.Instance);
        Check((await otherQueueHistory.ListAsync(workerCt)).Count == 0 &&
            await otherQueueHistory.GetAsync(history[0].Id, workerCt) is null, "probe history is isolated by queue");
        Check(tracker.Evaluate(true).Action == ApimOutageAction.SendToApim,
            "shared recovery permits normal polling when gateway and RTA are healthy");
    }
    finally { await worker.StopAsync(CancellationToken.None); }
}


// Exercise the actual RTA notification serializer, request headers and HTTP response handling
// using a fake transport. No real RTA API, token or API key is contacted.
Environment.SetEnvironmentVariable("RequestHistoryStorageConnectionString", "UseDevelopmentStorage=true");
var originalApiKey = Environment.GetEnvironmentVariable("x-api-key");
Environment.SetEnvironmentVariable("x-api-key", "test-rta-key");
try
{
    async Task TestNotificationAsync(string adminBase, HttpStatusCode responseStatus, string expectedKey,
        string description, string reuse = "", string distinctKey = "", string? responseBody = null, string configuredKey = "")
    {
        var notificationOptions = Options.Create(new ClaimProcessorOptions
        {
            AppApiBaseUrl = "https://rta.example.invalid/api",
            AppApiScope = "api://fake/.default",
            RTANotificationsBaseURL = adminBase,
            RTANotificationsPath = "/admin/notifications",
            RTANotificationsUseRtaApiKey = reuse,
            RTANotificationsApiKey = distinctKey,
            XApiKey = configuredKey
        });
        using var handler = new NotificationTestHandler(responseStatus, responseBody);
        using var http = new HttpClient(handler);
        var logger = new NotificationTestLogger();
        var notificationClient = new RtaNotificationClient(new NotificationTestHttpFactory(http),
            new NotificationTestAuth(), notificationOptions,
            new IntegrationOutageState(notificationOptions, Microsoft.Extensions.Logging.Abstractions.NullLogger<IntegrationOutageState>.Instance),
            logger);
        var keyExpected = !string.IsNullOrEmpty(expectedKey);
        Check(notificationClient.IsConfigured == keyExpected, description + " endpoint and required key readiness");
        var checklistConfig = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["AppApiBaseUrl"] = "https://rta.example.invalid/api",
            ["RTANotificationsBaseURL"] = adminBase,
            ["RTANotificationsPath"] = "/admin/notifications",
            ["RTANotificationsUseRtaApiKey"] = reuse,
            ["RTANotificationsApiKey"] = distinctKey,
            ["x-api-key"] = configuredKey
        }).Build();
        var keyCheck = new ConfigurationChecklist(checklistConfig, "RTA", true).Evaluate().Checks
            .Single(c => c.Name == "RTA notification API key (required)");
        Check(keyCheck.Status == (keyExpected ? "Ready" : "Warning"), description + " checklist matches actual API key readiness");
        Check(!keyCheck.Details.Contains("test-rta-key") && !keyCheck.Details.Contains("admin-key") &&
            !keyCheck.Details.Contains("bound-key"), description + " checklist does not expose API keys");
        var accepted = await notificationClient.SendIncidentAsync("DOCMP", "DOCMP_UNAVAILABLE",
            "IntegrationRecoveryWorker.ExecuteAsync", "Generic problem",
            new Dictionary<string, string> { ["INCIDENT_ID"] = "sample-incident" }, CancellationToken.None);
        if (!keyExpected)
        {
            Check(!accepted && handler.Method is null && handler.Body is null && handler.Bearer is null,
                description + " no HTTP request when required API key is unavailable or unauthorized");
            Check(logger.Messages.Any(l => l.Contains("required x-api-key unavailable")), description + " safe missing-key diagnostic");
            return;
        }
        Check(accepted == ((int)responseStatus >= 200 && (int)responseStatus < 300), description + " HTTP acceptance matches status");
        Check(handler.ApiKey == expectedKey, description + " expected API key policy");
        Check(handler.Bearer == "fake-token", description + " existing bearer attached");
        Check(handler.Method == HttpMethod.Post && handler.Endpoint == adminBase.TrimEnd('/') + "/admin/notifications",
            description + " correct POST endpoint");
        using var payload = JsonDocument.Parse(handler.Body!);
        var root = payload.RootElement;
        Check(root.GetProperty("SOURCE").GetString() == "PULSE" &&
            root.GetProperty("EXTERNAL_CORRELATION_ID").ValueKind == JsonValueKind.Null &&
            root.GetProperty("EMAIL_SUBJECT").GetString() == "Error occurred within RTA DocMP Integration Application" &&
            root.GetProperty("EMAIL_BODY").GetString() == "Generic problem" &&
            root.GetProperty("LOCATION_IDENTIFIER").GetString() == "IntegrationRecoveryWorker.ExecuteAsync" &&
            !root.TryGetProperty("REQUEST_ID", out _) && !root.TryGetProperty("REQUEST_QUEUE_ID", out _) &&
            root.GetProperty("NOTIFICATION_ATTRS").EnumerateArray().Any(a => a.GetProperty("NAME").GetString() == "INCIDENT_ID"),
            description + " original incident JSON contract");
        Check(logger.Messages.Any(l => l.Contains("attempting POST")) && logger.Messages.Any(l => l.Contains("HTTP " + (int)responseStatus)),
            description + " attempt and HTTP result logged");
        Check(!logger.Messages.Any(l => l.Contains("test-rta-key") || l.Contains("fake-token") || l.Contains("sensitive-validation-value")),
            description + " secrets and response values not logged");
        if (responseStatus == HttpStatusCode.BadRequest)
            Check(logger.Messages.Any(l => l.Contains("ValidationFields=LOCATION_IDENTIFIER")), "400 response logs validation field name");
    }
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.Created, "test-rta-key", "same-origin 201");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.NoContent, "test-rta-key", "same-origin 204");
    await TestNotificationAsync("https://rta-admin.example.invalid", HttpStatusCode.Accepted, "", "separate origin refuses unapproved shared key");
    await TestNotificationAsync("https://rta-admin.example.invalid", HttpStatusCode.OK, "test-rta-key", "separate origin explicit shared key", reuse: "true");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.OK, "", "disabled reuse without dedicated key is rejected", reuse: "false");
    await TestNotificationAsync("https://rta-admin.example.invalid", HttpStatusCode.OK, "admin-key", "dedicated notification key", distinctKey: "admin-key");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.BadRequest, "test-rta-key", "HTTP 400 rejection",
        responseBody: """{"errors":{"LOCATION_IDENTIFIER":["sensitive-validation-value"]}}""");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.Unauthorized, "test-rta-key", "HTTP 401 rejection");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.InternalServerError, "test-rta-key", "HTTP 500 rejection");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.OK, "", "invalid reuse setting", reuse: "invalid");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.OK, "admin-key", "dedicated key overrides disabled reuse", reuse: "false", distinctKey: "admin-key");
    Environment.SetEnvironmentVariable("x-api-key", null);
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.OK, "", "same-origin missing key");
    await TestNotificationAsync("https://rta.example.invalid/api", HttpStatusCode.OK, "bound-key", "configuration-bound key fallback", configuredKey: "bound-key");
}
finally { Environment.SetEnvironmentVariable("x-api-key", originalApiKey); }

sealed class NotificationTestHandler(HttpStatusCode result, string? responseBody) : HttpMessageHandler
{
    public string ApiKey { get; private set; } = "";
    public string? Bearer { get; private set; }
    public string? Endpoint { get; private set; }
    public HttpMethod? Method { get; private set; }
    public string? Body { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        if (request.Headers.TryGetValues("x-api-key", out var keys)) ApiKey = keys.Single();
        Bearer = request.Headers.Authorization?.Parameter;
        Endpoint = request.RequestUri?.AbsoluteUri;
        Method = request.Method;
        Body = await request.Content!.ReadAsStringAsync(cancellationToken);
        return new HttpResponseMessage(result)
        {
            Content = new StringContent(responseBody ?? "", Encoding.UTF8, "application/json")
        };
    }
}

sealed class NotificationTestHttpFactory(HttpClient client) : IHttpClientFactory
{
    public HttpClient CreateClient(string name) => client;
}

sealed class NotificationTestAuth : IAuthHeaderProvider
{
    public Task ApplyBearerTokenAsync(HttpRequestMessage request, string scope, CancellationToken cancellationToken)
    {
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", "fake-token");
        return Task.CompletedTask;
    }
}

sealed class NotificationTestLogger : ILogger<RtaNotificationClient>
{
    public List<string> Messages { get; } = [];
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Messages.Add(formatter(state, exception));
}


sealed class ProbeNoResponseHandler : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
        Task.FromException<HttpResponseMessage>(new HttpRequestException("Simulated transport failure"));
}

sealed class RecoverySequenceHandler : HttpMessageHandler
{
    private int _calls;
    public int Calls => Volatile.Read(ref _calls);
    public HttpMethod? Method { get; private set; }
    public string? Endpoint { get; private set; }
    public string? Bearer { get; private set; }
    public string? Body { get; private set; }
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Method = request.Method;
        Endpoint = request.RequestUri?.AbsoluteUri;
        Bearer = request.Headers.Authorization?.Parameter;
        Body = await request.Content!.ReadAsStringAsync(cancellationToken);
        var call = Interlocked.Increment(ref _calls);
        var response = new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(call == 1
                ? """{"errorCode":"ACC-NOTF-001","status":400}"""
                : """{"errorCode":"ACC-NOTF-001","status":404}""", Encoding.UTF8, "application/json")
        };
        response.Headers.TryAddWithoutValidation("X-Pulse-Response-Token", "test-token");
        return response;
    }
}

sealed class HealthyGatewayTest : IHealthGate
{
    private static readonly HealthResult Healthy = new(true, "Fake", 200);
    public Task<HealthResult> CheckApimAsync(CancellationToken cancellationToken) => Task.FromResult(Healthy);
    public Task<HealthResult> CheckRtaAsync(CancellationToken cancellationToken) => Task.FromResult(Healthy);
    public Task<(HealthResult AppApi, HealthResult Apim)> CheckAsync(CancellationToken cancellationToken) =>
        Task.FromResult((Healthy, Healthy));
    public Task<(HealthResult RtaApi, HealthResult RtaDatabase, HealthResult Apim)> CheckDetailedAsync(CancellationToken cancellationToken) =>
        Task.FromResult((Healthy, Healthy, Healthy));
}

sealed class RecoveryTestLogger<T> : ILogger<T>
{
    public ConcurrentQueue<string> Messages { get; } = new();
    public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
    public bool IsEnabled(LogLevel logLevel) => true;
    public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
        Func<TState, Exception?, string> formatter) => Messages.Enqueue(formatter(state, exception));
}
