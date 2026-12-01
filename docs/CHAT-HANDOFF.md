# Project Pulse chat handoff

Updated 2026-11-30. This is a working context checkpoint, not a transcript. Verify current branch and code before editing.

## Start here

- Active container repository: `mialtamo/ProjectPulseAppContainer` (`main`). Related repositories: `mialtamo/Project-Pulse` (legacy Function App) and `mialtamo/ProjectPulse-API`.
- Read `docs/DEVELOPMENT-PROMPT.md`, `docs/PRODUCT-SPEC.md`, `docs/ARCHITECTURE.md`, `docs/CONFIGURATION.md`, and relevant current source. Source wins over stale documentation.
- .NET 10 ASP.NET Core on Azure Container Apps, Docker port 8080. Continuous BackgroundService; do not reintroduce Functions timer triggers or copy the legacy deployment workflow.
- Preserve APIM response/token validation, RTA writeback, Service Bus fallback, request history, managed identity and Application Insights. POC normally uses one replica. RTA and SERVICEBUS roles are distinct.
- Use PowerShell for Azure operational commands. Keep changes narrowly scoped; verify existing behavior, tests and deployment impact before merging. Never include secrets or real claim payloads in handoff files.

## Current task

Support `POLL_INTERVAL_SECONDS=0.5` (500 ms) in `ContainerApp/ClaimPollingWorker.cs`. Prior code used integer parsing, 1-300 second clamp, 5 second fallback. Branch `fix/subsecond-polling` changes parsing to invariant finite doubles, clamps to 0.1-300 seconds and retains 5 second fallback. Existing worker awaits each cycle, then waits for the remaining target interval or a manual trigger. Long cycles do not overlap; manual triggers may bypass the wait. No other runtime behavior is intentionally changed. Configuration and architecture docs are updated. Build/runtime validation has not been performed in the chat environment; review CI and test before deploying.

## Continuing in a new chat

Ask ChatGPT to read this file and the development prompt from GitHub, inspect latest main and any outstanding PRs, and continue from verified repository state. Update this checkpoint after meaningful changes with decisions, files, PR/commit identifiers, test results, unresolved issues and next steps. Older conversation-only decisions may be missing; do not infer them as facts.
