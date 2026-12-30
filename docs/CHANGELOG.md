# Change log

## 2026-12-30 - Build 0.0.123

- Customer confirmed the RTA admin notification endpoint requires x-api-key. Require a configured key before reserving or sending notifications, automatically reuse the ordinary RTA key on the same origin, and keep the explicit opt-in/dedicated-key protection for separate origins. Expose actual readiness in the configuration checklist without logging secrets. No changes to the notification JSON or bearer authentication.
- Add a persistent browser-local Hide/Show DOCMP probes control on requests.html. Hiding pauses the section refresh but does not disable actual recovery probes, storage, or notifications.
- Add regression checks for missing/unauthorized API keys, bound configuration fallback, HTTP 500, checklist readiness and the new probe control. CI and customer deployment validation pending.

## 2026-12-29 - Build 0.0.122

- Add the orange, admin-only DOCMP synthetic probe history on requests.html, shared across both roles and excluded from claim metrics and writebacks. Expand each probe to inspect the attempted request and received response, including no response, metadata and shared-state outcome. Bound retention to the most recent 50 probes and body capture to 16,000 characters; redact known echoed credentials. Console and Application Insights receive diagnostic metadata only.

- Follow-up after customer reported no RTA admin notifications in 0.0.121: notification client previously omitted x-api-key, treated only HTTP 200 as accepted, and discarded response diagnostics. Reuse RTA key for same origin, support explicit reuse or a dedicated key for separate notification origin, accept successful 2xx responses, prevent redirects and log each attempt/result without credential or payload values.
- Report safe validation-field names on rejected responses. Preserve notification JSON schema, subject, bearer scope and consolidated incident behavior.
- Ensure actual APIM gateway 502/503/504 triggers an incident even with a JSON errorCode; log untrusted outage markers and treat them as generic integration failures, not confirmed DOCMP outages. Prevent notification-unconfigured replicas from taking alert leases and prioritize initial alerts over overdue probes.
- Address reported persistent recovery latch: show probe readiness in checklist, log exact safe response mismatch and reservation/commit outcome, prevent unconfigured replicas from reserving confirmed DOCMP recovery probes. Add full worker-to-probe-to-shared-storage integration regression test. Recovery remains authenticated and JSON-based.
- Add fake-HTTP transport notification regression checks. PR #82: GitHub Actions run 52600577348 passed the .NET Release build and all 112 checks, including the complete recovery worker test. Customer root cause not yet confirmed; live logs and deployment verification pending.


## 2026-12-28 - Build 0.0.121

- Coordinate a durable APIM/DOCMP outage and one consolidated admin notification across both runtime roles and replicas.
- Recognize authenticated APIM backend outage markers before DOCMP business-error handling. Gate real requests on shared state; preserve per-record final RTA writebacks and absolute deadlines.
- Independently probe the read-only retrieval endpoint with an environment-configured synthetic payload. Require the expected JSON errorCode/status and APIM response token, not HTTP 200 alone. Resume automatically after verified recovery.
- Preserve the RTA notification JSON contract, subject and source; use incident-level attributes. Allow hourly reminders only after further unsuccessful probes.
- Add configuration examples and recovery regression checks. PR #81: GitHub Actions run 52369227946 passed the .NET Release build and all 28 recovery, polling-mode and shared Azure Table emulator checks. Live customer APIM/DOCMP/RTA and Service Bus integration verification remains pending.

## 2026-12-17 - Build 0.0.120

- Send an RTA Create Notification for each normal terminal APIM retry exhaustion using the existing notification client, independently of the final failure-status writeback outcome.
- Include retry count, original deadline and last known APIM status; avoid sending raw response bodies in the new notification.
- Record notification success/failure in logs and exhaustion telemetry. Preserve existing retry deadlines and other notification triggers. Broker expiry before processing remains a separate limitation; delivery and deduplication across redelivery are not guaranteed.
- Increment VERSION to 0.0.120. Build and customer integration validation pending.

## 2026-12-17 - Build 0.0.119

- Remove retired IDEMPOTENCY_KEY from RTA initial/update/legacy writebacks, notifications and polling identity fallback; omit absent legacy key from new queue envelopes. Remove the retired field from old queued RTA PUT bodies before direct retry. Keep existing HTTP Idempotency-Key behavior for compatibility.

- Populate RTA API_CALL_HISTORY.EXTERNAL_CORRELATION_ID from the DOCMP x-docmp-traceid response header for initial and update success and failure writebacks.
- Missing, empty or whitespace-only values remain explicit JSON null. Reuse captured APIM response headers on exhausted retries and preserve serialized payloads on direct RTA writeback retries.
- No new settings, notification changes or retry behavior changes. Build and customer integration validation pending.

## 2026-12-14 - Build 0.0.118

- Report the DOCMP error-envelope numeric status (400-599) in RTA API_CALL_HISTORY.RESPONSE_HTTP_STATUS_CODE for initial and update requests, falling back to the actual APIM HTTP status if absent or invalid.
- Preserve actual APIM transport status for telemetry, internal request history, retry decisions and response validation. Preserve raw response and existing failure classification.
- Bump VERSION to 0.0.118. Build and integration verification pending.

## 2026-12-10 - Build 0.0.117

- Extend the existing RTA Create Notification payload with `SOURCE=PULSE` and granular `LOCATION_IDENTIFIER` at all four existing notification call sites, preserving existing behavior and configuration.
- Increment VERSION to 0.0.117. Customer endpoint acceptance and build validation pending.

## 2026-12-10 - Build 0.0.116

- Enforce minimum loaded .NET and ASP.NET Core version 10.0.16 for RTA polling, while keeping diagnostics accessible.
- Display installed and required runtime versions on HTML pages and /version; reject automatic and manual RTA pulls on noncompliant runtimes.
- Preserve Service Bus retry processing; show a security warning when outdated.
- Bump VERSION to 0.0.116. Build and integration verification pending.

## 2026-11-06 — Build 0.0.108

- Normalized configured HTTP base URLs and endpoint paths across RTA, APIM, health checks, status writebacks, and admin notifications. Leading/trailing slashes are optional; URL joins avoid duplicate path separators and preserve base URL prefixes.
- Bumped the base image version in `VERSION` to `0.0.108`.

## 2026-11-06 — Build 0.0.107

- Updated deployment and product documentation to describe update-request routing, HTTP method, field mapping, idempotency header, and update-specific writeback.
- Replaced the concrete update endpoint example with generic relative-path guidance.
- Bumped the base image version in `VERSION` to `0.0.107`.

## 2026-11-06 — Build 0.0.106

- Routed incoming `UPDATE_REQUEST` records to the separately configurable `ApimUpdateAdjudicationPath` using HTTP PUT; other request types continue to use `ApimAdjudicationPath` with HTTP POST.
- Kept backward compatibility: if the update path is unset, update requests use the existing adjudication path and a warning is logged.
- Recorded the selected APIM endpoint and HTTP method in the generated RTA API call history for applicable status payloads.
- Mapped `UPDATE_REQUEST` request fields from `UPDATE_REQUEST_METADATA` into the DOCMP payload, including a list of individual, family, and costshare accumulator deltas.
- Added update-specific RTA writeback: `INITIAL_REQUEST_METADATA` is null and the DOCMP response JSON is stored in `UPDATE_REQUEST_METADATA`. The existing initial-request response handling is unchanged.
- Bumped the image version in `VERSION` to `0.0.106`.

## 2026-11-02 — Build 0.0.87

- Grouped request history by Unique ID so repeated processing runs appear as one transaction summary instead of separate top-level status rows.
- Added an expandable visual lifecycle for each loaded run: received from RTA/mock source, APIM POST attempt, APIM response, Service Bus activity, and RTA status PUT. HTTP status and business response code remain separate, and missing milestones are shown as unrecorded rather than assumed outcomes.
- Counts distinguish visible transactions from loaded history records and the total matching history-record count. Loading more pages can add earlier runs to an existing transaction.
- Bumped the ACR image tag in `VERSION` to `0.0.87`; the deployment workflow uses this tag for both RTA and Service Bus Container Apps.

# Change log

## 2026-11-02 — Build 0.0.86

- Added the admin-only `/ledger.html` request lifecycle ledger, linked from request history.
- Added filters for time range, status, destination, and processing role; search supports correlation/unique ID, RTA request ID, and batch ID. Results show matching counts separately from loaded pages.
- The ledger reconstructs its timeline from existing request-history milestones and does not add a separate event store or display payload bodies. It identifies APIM as an attempt recorded before the POST, not confirmed receipt; absent later milestones mean no outcome is stored for that stage.
- Updated the request-history API to accept status, destination, and processing-role filters used by the ledger.
- Bumped the ACR image tag in `VERSION` to `0.0.86`. This tag is separate from the UI version label and Azure revision number. The deployment workflow targets both the RTA and Service Bus Container Apps; rollout completion should be confirmed by checking each app's latest ready revision.

The ledger was merged in [PR #37](https://github.com/mialtamo/ProjectPulseAppContainer/pull/37). The build tag is an image identifier, not an assertion that Azure has finished making the resulting revision ready.


