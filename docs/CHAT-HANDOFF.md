# Project Pulse chat handoff

Updated 2026-12-17. This is a working context checkpoint, not a transcript. Verify current branch and code before editing.

## Start here

- Active container repository: `mialtamo/ProjectPulseAppContainer` (`main`). Related repositories: `mialtamo/Project-Pulse` (legacy Function App) and `mialtamo/ProjectPulse-API`.
- Read `docs/DEVELOPMENT-PROMPT.md`, `docs/PRODUCT-SPEC.md`, `docs/ARCHITECTURE.md`, `docs/CONFIGURATION.md`, and relevant current source. Source wins over stale documentation.
- .NET 10 ASP.NET Core on Azure Container Apps, Docker port 8080. Continuous BackgroundService; do not reintroduce Functions timer triggers or copy the legacy deployment workflow.
- Preserve APIM response/token validation, RTA writeback, Service Bus fallback, request history, managed identity and Application Insights. POC normally uses one replica. RTA and SERVICEBUS roles are distinct.
- Increment the root `VERSION` patch number for each application release and update `docs/CHANGELOG.md` and this handoff. The deployment workflow appends its run number to the base release.
- Use PowerShell for Azure operational commands. Keep changes narrowly scoped; verify existing behavior, tests and deployment impact before merging. Never include secrets or real claim payloads in handoff files.

## Completed polling change

Support `POLL_INTERVAL_SECONDS=0.5` (500 ms) in `ContainerApp/ClaimPollingWorker.cs`. Prior code used integer parsing, 1-300 second clamp, 5 second fallback. Branch `fix/subsecond-polling` changes parsing to invariant finite doubles, clamps to 0.1-300 seconds and retains 5 second fallback. Existing worker awaits each cycle, then waits for the remaining target interval or a manual trigger. Long cycles do not overlap; manual triggers may bypass the wait. No other runtime behavior is intentionally changed. Configuration and architecture docs are updated. Build/runtime validation has not been performed in the chat environment; review CI and test before deploying.

## Runtime security guard (2026-12-10, release 0.0.116, PR #76)

Microsoft's December 8, 2026 .NET 10 security update establishes 10.0.16 as the current minimum for both the loaded .NET and ASP.NET Core runtimes. Deployment workflow commit 4cb6ec829c57e63531a610e8e06c8bd465e210da forces fresh base images and checks both runtimes before pushing; the RTA revision 0000130 was verified by the operator to run 10.0.16. The application guard on branch fix/runtime-security-guard keeps the web host available, displays detected and required versions on all five HTML routes and /version, blocks RTA worker startup, manual polls and pending-record fetches on unsupported versions. Service Bus retry processing remains unchanged by request; it still displays an upgrade warning if noncompliant. The version floor is compiled into the application and must be reviewed after future advisories, together with the build workflow floor. This is a business-processing guard, not a fix for vulnerabilities in the diagnostic web host. Upgrade or restrict access to outdated deployments promptly. Build and runtime integration checks for this application change are not yet verified.

## RTA notification contract (release 0.0.117)

Customer added top-level SOURCE and LOCATION_IDENTIFIER to the existing Create Notification API. Modify the existing `Services/RtaNotificationClient.cs` only as the centralized sender; its interface and four existing call sites now supply SOURCE=PULSE and component/method location. Preserve existing FAILURE_SOURCE and FAILURE_TYPE attributes, request identifiers, auth, endpoint settings, triggers and retries. Do not create parallel notification services or add configuration. Build and customer API acceptance not yet verified.

## DOCMP status writeback (release 0.0.118)

Customer requires API_CALL_HISTORY.RESPONSE_HTTP_STATUS_CODE to reflect the DOCMP error-envelope status rather than the APIM transport status when they differ. Extend existing ClaimProcessor.TryParseApimError to capture numeric 400-599 status for DOCMP envelopes identified by errorCode, pass it only to the initial/update RTA error writeback builders, and fall back to actual APIM status otherwise. Keep actual HTTP telemetry, retry decisions, response-token validation and raw response unchanged. Build and customer acceptance pending.

## DOCMP trace ID mapping (release 0.0.119)

Customer requires API_CALL_HISTORY.EXTERNAL_CORRELATION_ID on INITIAL_REQUEST and UPDATE_REQUEST success and failure writebacks to contain the x-docmp-traceid response header from DOCMP through APIM. Reuse existing serialized response headers, including saved headers on exhausted APIM retries, and one shared case-insensitive extractor in ClaimProcessor. Missing, empty or whitespace-only values produce explicit JSON null without blocking processing. Direct RTA writeback retries already persist the exact serialized payload. Preserve the original RTA correlation ID, status mapping, notification contract and validation. No new configuration. Build and customer integration validation pending; APIM forwarding not independently verified.

## Retired RTA JSON idempotency field (same unreleased 0.0.119, PR #79)

Customer removed IDEMPOTENCY_KEY from the RTA JSON contract. Omit it from initial/update/legacy RTA writeback and notification attributes; remove it from previously queued direct RTA writebacks before retry. Polling duplicate observation uses correlation ID. New retry envelopes omit the absent legacy key; old envelopes remain readable. The separate APIM HTTP Idempotency-Key header is retained, with the preexisting optional legacy input and batch ID fallback; no assumption that DOCMP removed this HTTP header requirement. Raw historical payloads are unchanged. Build/integration verification pending.

## APIM retry exhaustion notification (release 0.0.120)

Customer broke APIM connectivity, observed claims buffered to Service Bus, but received no notifications after ten minutes. Source review confirmed normal ClaimProcessor.FinalizeApimRetryAsync sent a final RTA failure-status PUT but never called Create Notification; Alerted disposition did not imply notification delivery. The existing finalization now attempts the existing RTA notification client once per terminal invocation, before the final PUT, with SOURCE=PULSE, LOCATION_IDENTIFIER=ClaimProcessor.FinalizeApimRetryAsync, FAILURE_SOURCE=APIM and FAILURE_TYPE=APIM_RETRY_WINDOW_EXHAUSTED, original claim IDs, retry count, deadline and last known HTTP status. Notification failure is logged and does not block final writeback; exhaustion telemetry records notificationSent. No new configuration or changes to deadlines. Verify notifications endpoint/auth on SERVICEBUS role, successful and failed final PUTs, and absent HTTP status for network failures. Broker TTL expiry without worker pickup and duplicate delivery remain limitations; no durable exactly-once guarantee. Build and customer integration validation pending.

## Continuing in a new chat

Ask ChatGPT to read this file and the development prompt from GitHub, inspect latest main and any outstanding PRs, and continue from verified repository state. Update this checkpoint after meaningful changes with decisions, files, PR/commit identifiers, test results, unresolved issues and next steps. Older conversation-only decisions may be missing; do not infer them as facts.

## 0.0.121 proposed consolidated notifications

Shared table reservation throttles generic admin notifications across roles. RTA_NOTIFICATION_REPEAT_SECONDS defaults to 3600. Validated DOCMP unavailable responses trigger notification and retry; APIM health failures attempt notification each poll subject to throttle. Per-record APIM exhaustion suppressed. This is incomplete: no recovery reset or independent DOCMP health probe, so reminders require observed failures and new outages within the cooldown are suppressed. Do not merge before completing and validating these behaviors.
