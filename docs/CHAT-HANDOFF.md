# Project Pulse chat handoff

Updated 2026-12-29. This is a working context checkpoint, not a transcript. Verify current branch and code before editing.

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
 
## 0.0.121 consolidated incident notifications and synthetic recovery

Branch fix/consolidated-outage-notifications extends both runtime roles with shared queue-scoped Table Storage outage coordination, cross-replica ETag leases, and an independent recovery worker. The existing RTA notification API JSON, subject, SOURCE and LOCATION_IDENTIFIER are retained; incident attributes replace per-claim data. Initial alert is independent of claim exhaustion, with hourly reminders only following failed probes. APIM marker classification precedes business errors and requires the response token for confirmed DOCMP outage. Both roles stop real APIM sends while latched, including after waiting at the concurrency gate; the RTA role follows configured outage mode, and Service Bus continues original bounded retry/final status processing. The synthetic POST uses DOCMP_RECOVERY_PROBE_PAYLOAD, expected JSON errorCode/status (defaults ACC-NOTF-001 and 404), response-token validation and existing APIM authentication. No claim history, Service Bus or RTA writeback from probes. The approved payload is supplied separately as a secret/env value in both apps, never committed. APIM gateway health alone cannot clear a confirmed DOCMP outage. Configure identical namespace, queue and storage/table across roles. Broker TTL and processing capacity limit timely final writebacks, and notification delivery cannot be exactly-once in ambiguous network/crash cases. PR #81: GitHub Actions run 52369227946 passed the .NET Release build and all 28 recovery, polling-mode and shared Azure Table emulator checks. Live customer APIM/DOCMP/RTA and Service Bus integration verification remains pending. See CONFIGURATION.md for settings and APIM on-error requirements.


## 0.0.122 notification delivery follow-up

Customer reports zero admin notifications after deploying 0.0.121. Code review found missing x-api-key on the existing notification sender, acceptance limited to HTTP 200, and no validation-field or pre-send diagnostics. Correct those issues while retaining JSON and bearer scope. Same-origin RTA key reuse is automatic; cross-origin reuse is opt-in via RTANotificationsUseRtaApiKey=true or configure RTANotificationsApiKey separately. Disable reuse for bearer-only auth. Actual 502/503/504 and unusable explicit outage markers now open generic integration incidents when no validated DOCMP marker exists. A replica lacking a notification endpoint no longer owns the alert lease; initial alert takes priority over a due probe. Added fake HTTP transport coverage including headers, contract, status and diagnostics, plus shared-storage lease regression. PR #82 GitHub Actions run 52578917755 passed the .NET Release build and all 95 regression checks, including fake HTTP transport and shared Azure Table emulator. Customer logging and endpoint auth requirements requested; live root cause not confirmed.
