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
    var alerts = await Task.WhenAll(pulse.TryTakeWorkAsync(ct), pulseSb.TryTakeWorkAsync(ct));
    var alert = alerts.Single(x => x is not null)!;
    Check(!alert.IsProbe, "only one initial incident notification lease exists");
    await pulse.CompleteWorkAsync(alert, true, ct);
    Check(await pulseSb.TryTakeWorkAsync(ct) is null, "second role cannot send a duplicate notification");
    await pulseSb.ObserveFailureAsync(false, ct);
    Check((await pulseSb.GetAsync(ct)).RequiresDocmpProbe, "gateway-only observation cannot weaken the DOCMP latch");
    await Task.Delay(TimeSpan.FromSeconds(5.5), ct);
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
}
