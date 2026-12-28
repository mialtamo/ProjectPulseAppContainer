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
