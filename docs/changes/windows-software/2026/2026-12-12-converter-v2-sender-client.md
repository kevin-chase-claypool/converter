---
id: WSW-20261212-010
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - sender-client
  - sender-core
  - workflow-gate
  - converter-v2-host
tags:
  - sender-client
  - bearer-auth
  - owner-lease
  - upload
  - preflight
  - start-print
  - motion-gate
  - idempotency
  - safety-reasons
  - windows
  - pi4
related:
  - WSW-20261212-009
  - WSW-20261212-008
  - ADR-020
  - ADR-026
  - ADR-027
  - ADR-028
---

# Add the Converter V2 sender client behind the safe workflow gate

## Summary

Added a typed Windows sender API client and connected the Device stage to:

- authenticate to one Pi sender;
- acquire/renew the single owner lease;
- upload immutable G-code with exact hashing and idempotency;
- validate the stored program;
- run current safety preflight;
- start only when hardware authority and fresh safe evidence permit it.

Non-motion upload is no longer circularly blocked by safe-state evidence that
can only be obtained after upload. Start Print remains fail-closed.

## Reason

The sender service already exposed authenticated jobs, ownership, preflight, and
lifecycle routes, but Converter V2 had no typed client. Upload and Start were
hard-coded disabled, so the desktop could not participate in the intended
OrcaSlicer-like device workflow.

The old gate also required safe evidence before upload, while Preflight requires
a persisted job. ADR-028 separates disk-only upload from motion authority.

## Implementation

- Added `ConverterV2.Sender.Client` with `SenderApiClientOptions`,
  `ISenderApiClient`, `HttpSenderApiClient`, typed status/job/error contracts,
  and `SenderWorkflowActions`.
- Added bearer authentication on all API calls and a single in-memory owner
  lease with renewal and release.
- Added exact UTF-8 G-code file reading, 8 MiB validation, SHA-256 calculation,
  stable default idempotency keys, and the sender's profile/duration headers.
- Added structured parsing for HTTP `401`, `409`, `413`, and `507` responses,
  including Preflight `reasons`.
- Refined `WorkflowGate`:
  - Upload needs planned job + authenticated sender + matching profile;
  - Start additionally needs hardware authority + fresh safe evidence.
- Added Device-stage sender URL, token-configured indicator, check-sender
  command, sender/job status, Upload, upload-plus-fresh-preflight-plus-start,
  and standalone Start.
- Added environment/default configuration:
  - `CONVERTER_V2_SENDER_TOKEN`;
  - `CONVERTER_V2_SENDER_URL`;
  - `CONVERTER_V2_SENDER_PROFILE_ID`;
  - launch arguments for URL/profile identity.
- Changed the default HMI URL to the live read-only monitor.
- Added UI lockout while a sender operation is in progress and invalidates
  authentication evidence when the sender URL changes.

## Verification

- Restore lock files updated through explicit `--force-evaluate`, then locked
  restore passed.
- Debug build passed with zero warnings/errors.
- xUnit v3/MTP passed `69/69`.
- Client tests cover:
  - bearer auth and status deserialization;
  - owner-lease reuse;
  - upload headers and unmodified G-code body;
  - Uploaded -> Validated -> Preflight ordering;
  - structured 409 reasons;
  - exact file hashing/idempotency;
  - no HTTP call when a motion action is gated off;
  - status -> upload -> validate -> fresh preflight -> start ordering.
- A process-level integration test starts the actual ASP.NET sender service on
  loopback, authenticates with the client, uploads/validates exact G-code, and
  receives the real fail-closed Preflight `409` reasons.
- View-model tests cover mock-mode upload availability, locked Start, hardware
  authority, Ready preflight, and URL-change invalidation.
- Real WPF render self-test passed:
  - WPF started and shaders compiled;
  - 5 paths / 169 vertices;
  - complete framebuffer;
  - RGBA `31,199,235,255`;
  - OpenGL `NoError`.

## Struggles and rejected approaches

- Keeping Upload behind fresh safety evidence was rejected because Preflight
  requires an uploaded job, creating a circular workflow.
- Letting the UI call arbitrary sender URLs or HMI JavaScript was rejected.
  The client uses only typed sender routes.
- Reusing a previous Ready preflight for upload-and-start was rejected. The
  combined path always performs a fresh preflight before Start.
- Treating a reachable mock sender as motion authority was rejected. Start
  requires `hasHardwareAuthority=true` and current safe evidence.
- Storing the bearer token in UI, URLs, or configuration files was rejected.
  The Windows client reads a user environment variable and never renders it.

## Risks and follow-up

- The deployed sender remains mock/fail-closed, so production Start is still
  impossible.
- Windows cannot directly reach Pi loopback until an authenticated Tailscale
  Serve or SSH forwarding route is configured.
- Pause, Resume, Stop, recovery UI, and operation cancellation are not wired.
- The client caches a sender client by URL; token rotation requires recreating
  the client or restarting the host until focused token-rotation work lands.
- The current profile identity is explicitly configured and provisional until
  machine/profile manifests become authoritative.
- No physical upload/start test is possible without the real safe-state
  provider; tests use a synthetic hardware-authority response.

## Files

- `v2/src/ConverterV2.Sender.Client/**`: client, options, contracts, and gated
  action sequencing.
- `v2/src/ConverterV2.Workflow/WorkflowGate.cs`: separated upload/start gates.
- `v2/src/ConverterV2.Host/**`: Device UI, startup options, commands, and
  operation orchestration.
- `v2/tests/ConverterV2.Tests/SenderApiClientTests.cs`,
  `SenderMainViewModelTests.cs`, `WorkflowTests.cs`: client/gate coverage.
- `docs/decisions/ADR-028-non-motion-upload-before-start-gate.md`: gate
  refinement.
