---
id: WSW-20261222-006
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/app.js
  - hmi/desktop/desktop.js
  - hmi/operator-controls.js
  - hmi/server.py
  - v2/src/ConverterV2.Sender.Core/SenderSupervisor.cs
  - v2/src/ConverterV2.Sender.Service/Program.cs
tags:
  - hmi
  - history
  - reprint
  - work-queue
  - sender
  - phone
  - desktop
  - operator-controls
related:
  - WSW-20261217-001
  - WSW-20261222-001
  - ADR-106
---

# Reprint completed CMYK history from the HMI

## Summary

Completed entries in the last-10 **Past prints** list now expose a
confirmation-protected **Reprint** button on both the phone touch HMI and the
laptop desktop console. A reprint creates a fresh four-job Y→C→M→K queue
package, leaves the completed history record untouched, and enters the normal
Validate → Preflight → safety → Start and per-channel continuation flow.

## Reason

Past prints were display-only. Completed jobs are immutable, hash-bound, and
correctly rejected for Start, so reusing their IDs or resetting `Completed`
would weaken the audit trail and state machine. The operator wanted a practical
reprint without re-importing or re-converting artwork in Converter V2.

## Implementation

- Added owner-leased, bodyless
  `POST /api/v1/work-queue/packages/{packageId}/reprint` in the Sender service.
- `ReprintPackageAsync` resolves a completed source from `pastPrints`, verifies
  and reads all four immutable programs, creates fresh job IDs with the same
  hashes and metadata, and enqueues a fresh package carrying
  `reprintOfPackageId`.
- The reprint is allowed only when the work queue is empty. If its guarded
  print attempt is blocked, a retry reuses the same FIFO-head reprint copy
  instead of duplicating jobs. Another package or an active job causes a
  conflict before side effects.
- After enqueueing, the supervisor calls the existing package Print core, which
  preserves owner lease, channel order, validation, fresh safety preflight,
  Start, and trusted-completion continuation.
- Added fixed same-origin HMI proxy route
  `POST /api/sender/work-queue/packages/{packageId}/reprint`, with the HMI
  server owning and releasing the short-lived lease; no token reaches browser
  JavaScript.
- Shared `operator-controls.js` now exposes `canReprintPackage` and
  `requestReprintPackage`. The touch and desktop views add one button to each
  completed history card and require policy enabled, hardware authority,
  `canStartMotion`, fresh connected Idle controller, no active job, and an
  eligible queue. Both views require explicit confirmation.

## Verification

- Full .NET solution: **494/494 passed**, including new core tests for fresh
  job/package identity, preserved hashes and history, blocked retry without
  duplicates, queue-conflict no-side-effects, and persisted reprint link
  survive-restart behavior.
- Full HMI Python suite: **72/72 passed**, including default-disabled reprint,
  cross-origin/body rejection, owner-lease claim/release, fixed proxy path,
  CSS/JS asset contracts, and existing Start/runtime controls.
- `node --check` for changed JavaScript and both touch/desktop smoke suites
  passed, including disabled/enabled state, confirmation, same-origin path,
  and empty request body.
- Fitted-phone Chromium render produced a 95.5×44 logical-pixel Reprint button
  without shell overflow.
- Live deployed check: Sender returned 409 “No active owner lease” without a
  lease; the HMI proxy claimed and released the lease and relayed Sender’s 404
  for a nonexistent history package. Controller remained Idle with no active
  job or queue side effects.
- Sender OTA `7e1796f4-dirty-20261222172326` is active with rollback
  `097e7618-dirty-20261222004726` and archive SHA-256
  `70b2a64cdfcf9a5b5e210c1f2f05d62bf4f174694091bf762d30ef9651382deb`.
- HMI OTA `7e1796f4-dirty-20261222172407` is active with rollback
  `6e4134e1-dirty-20261222153018` and archive SHA-256
  `0054fb7b8b01cbfd0b39e150fdd75cd3f9160b0d3f219436d099539417ac15b7`.

## Struggles and rejected approaches

- Resetting completed job manifests or moving history back to the queue was
  rejected because it breaks immutable identity, completion evidence, and
  auditability.
- Allowing reprint behind unrelated queued work was rejected because the
  current continuation model only arms the FIFO-head package; that would create
  an unstartable queued copy.
- The first normal sender OTA (`7e1796f4-dirty-20261222172102`) rolled back:
  the old sender had to be SIGKILLed after its shutdown timeout, and the new
  process connected before the controller released the old telnet session,
  causing `ConnectAsync` to abort. The healthy rollback remained active.
  Stopping the sender, waiting six seconds, installing with `-NoRestart`,
  manually starting, and health-verifying succeeded with the same new binary.

## Risks and follow-up

- The production sender history was empty during verification, so a real
  physical reprint was not started. Core tests exercise the full state path;
  the first operator use should confirm an actual archived CMYK package on the
  same hardware path as normal package printing.
- Sender OTA should add an explicit controller-session release/retry boundary
  so an update cannot race the RP23CNC telnet listener. This is recorded as a
  roadmap task.

## Files

- `v2/src/ConverterV2.Sender.Core/IWorkQueueStore.cs`,
  `WorkQueueContracts.cs`, `FileSystemWorkQueueStore.cs`: reprint linkage
  metadata and validation.
- `v2/src/ConverterV2.Sender.Core/SenderSupervisor.cs`: immutable history
  clone, retry reuse, and guarded print entry.
- `v2/src/ConverterV2.Sender.Service/Program.cs`: owner-leased reprint route.
- `hmi/server.py`: fixed same-origin reprint proxy with server-owned lease.
- `hmi/operator-controls.js`, `hmi/app.js`, `hmi/desktop/desktop.js`: shared
  eligibility/request policy and phone/desktop Reprint controls.
- `hmi/styles.css`, `hmi/desktop/desktop.css`: compact history action layout.
- `hmi/tests/smoke.cjs`, `hmi/tests/desktop_smoke.cjs`,
  `hmi/tests/test_monitor_proxy.py`, `v2/tests/ConverterV2.Tests/WorkQueueTests.cs`:
  behavior, routing, safety, and UI contracts.
- `docs/decisions/ADR-106-reprint-completed-history-as-fresh-queue-package.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`,
  `v2/src/ConverterV2.Sender.Service/README.md`, `hmi/README.md`,
  `hmi/deploy/OTA.md`: architecture, API, current-state, and release records.
- `docs/report/lab-notes/2026-12-22-hmi-reprint-history.md`,
  `docs/project/ENGINEERING_LOG.md`, `docs/project/ROADMAP.md`: verification,
  failed OTA evidence, milestone, and deployment hardening follow-up.
