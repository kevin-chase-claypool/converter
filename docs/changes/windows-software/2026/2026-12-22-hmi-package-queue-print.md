---
id: WSW-20261222-024
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - hmi/server.py
  - hmi/operator-controls.js
  - hmi/app.js
  - hmi/desktop/desktop.js
  - hmi/index.html
  - hmi/desktop/index.html
tags:
  - hmi
  - phone
  - desktop
  - converter-v2
  - cmyk
  - package
  - work-queue
  - sender
  - operator-controls
related:
  - WSW-20261222-023
  - WSW-20261222-006
  - WSW-20261222-001
  - ADR-105
  - ADR-106
---

# Operate the FIFO print package from every HMI surface

## Summary

Queued CMYK packages are now operable from the phone touch HMI, the wide
`/desktop/` console, and the desktop console embedded in Converter V2's Device
stage. The FIFO-head package exposes a confirmation-protected **Start package
print** when queued or **Resume package print** when its next channel is
incomplete and no job is active. Sender starts Yellow first for a new package,
queues C → M → K, and remains the sole authority that advances later channels
after verified completion and fresh safety checks.

## Reason

Sender already owned `/api/v1/work-queue/packages/{packageId}/print`, the
Y→C→M→K package order, and automatic continuation after trusted completion.
Converter's Send and print path already invoked that route. The browser and
embedded Device views could only display the queue and reprint completed
history: their shared operator client exposed job Start and history Reprint,
and the HMI proxy had no fixed route for the existing package print action.
That left an upload-only package waiting with no practical start control
outside Converter V2 itself.

## Implementation

- Added one default-off-by-flag, bodyless, same-origin HMI route:
  `POST /api/sender/work-queue/packages/{packageId}/print`. It maps strict
  package IDs to the Sender's fixed `/api/v1/work-queue/packages/{id}/print`
  path, claims/releases the owner lease server-side, never accepts a channel
  or upstream path, and never returns the bearer or lease credential. The
  near-identical Reprint proxy now shares this bounded package-action helper.
- Added shared `canPrintPackage` and `requestPrintPackage` policy. Enablement
  requires runtime controls, hardware authority and `canStartMotion`, a
  connected/fresh Idle controller with no active operation, no active job, and
  the target package at the FIFO head in `Queued`, `Blocked`, or `InProgress`
  state. Every later package remains disabled.
- Phone, desktop, and embedded Converter Device cards show one clear
  **Start package print** or **Resume package print** action with a FIFO-wait
  note for later packages. Confirmation states Yellow → Cyan → Magenta → Black
  order, Yellow-first/next-incomplete behavior, verified-completion and fresh
  safety continuation, and the independent physical E-stop.
- Handled package summaries returned by the print action as queue records,
  not single-job records. Existing Pause/Resume/Stop and feed controls continue
  to operate the active channel from every UI. Desktop confirmation state now
  survives unrelated SSE updates and clears only when its package disappears.
- Advanced both entry documents to `20261222-packagequeue` so the deployed
  phone and embedded webview request the new scripts and styles.

## Verification

- Regression first failed because the proxy returned 404 for the package print
  route, both entry pages still requested `20261222-livecommission`, and
  neither view rendered `data-print-package`.
- After implementation, full HMI Python passed **78/78**, including default
  rejection, same-origin/body/suffix rejection, fixed upstream routing,
  owner-lease claim/release, credential absence, and cache-version assertions.
- Phone and desktop Node smoke suites pass with FIFO-head enablement,
  non-head waiting, active-job lockout, second-confirmation behavior, empty
  POST bodies, fixed route paths, package-response handling, and retained
  auto-print state. JavaScript syntax checks and Python compile checks pass.
- HMI OTA `b2c86c15-dirty-20261223010300` is active with rollback
  `a1951488-dirty-20261223000955` and archive SHA-256
  `87cc18b4b3c5ec5fcaf7fe8f27919fc9f7a86b6779a7702e799de135114c4ba8`.
  Touch/desktop pages and policy/monitor endpoints returned HTTP 200; both
  documents requested `20261222-packagequeue` assets; the deployed proxy and
  UI code contain the fixed route and package action; all HMI helper units
  are active.
- Pre/post-deploy Sender monitor remained `grblhal-telnet`, hardware authority
  true, controller connected/fresh Idle, no active job or operation, and an
  empty queue. No package-print, macro, or other motion-producing POST was sent
  during verification.

## Struggles and rejected approaches

- Reimplementing Y-first ordering or C→M→K advancement in browser JavaScript
  was rejected. Automatic continuation must remain Sender-owned so a UI
  disconnect cannot alter channel order or reuse stale safety evidence.
- Mapping arbitrary work-queue subpaths or accepting a channel/action field
  was rejected. The HMI exposes only fixed bodyless routes with strict IDs and
  server-owned credentials.
- Enabling package actions for every queued card was rejected because Sender
  deliberately accepts only the FIFO head; later cards now explain the wait.
- Reloading the phone or embedded Converter Device from stale unversioned
  assets was rejected. New asset query tokens plus existing no-store/Clear-Site-
  Data headers make the update visible after one full page reload.

## Risks and follow-up

- No real CMYK package was started during automated verification. The first
  operator Start/Resume request from the phone or embedded Converter Device
  remains a supervised physical acceptance check for the already-tested
  Sender Y→C→M→K path.
- A phone or Converter page that was already open before OTA must be fully
  closed/reopened or reloaded once to replace its running JavaScript document.
- Automatic continuation remains intentionally process-local in Sender and is
  not persisted across a Sender restart; after restart the operator must issue
  a fresh guarded package print/resume request.

## Files

- `hmi/server.py`: fixed package-print proxy and shared package-action lease
  transaction.
- `hmi/operator-controls.js`: shared eligibility and bodyless request policy.
- `hmi/app.js`, `hmi/desktop/desktop.js`: package action, confirmation,
  response handling, and queue rendering.
- `hmi/styles.css`, `hmi/desktop/desktop.css`: package-action layout beside
  history Reprint.
- `hmi/index.html`, `hmi/desktop/index.html`: cache-busting asset version.
- `hmi/tests/test_monitor_proxy.py`, `hmi/tests/smoke.cjs`,
  `hmi/tests/desktop_smoke.cjs`: routing, safety, lease, confirmation, and UI
  regressions.
- `hmi/README.md`, `hmi/deploy/OTA.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`,
  `docs/integration/INTERFACES.md`,
  `docs/integration/TAILSCALE_ACCESS.md`, `v2/README.md`: current behavior,
  interface, trust boundary, and deployment record.
- `docs/project/ENGINEERING_LOG.md`: milestone and verification entry.
