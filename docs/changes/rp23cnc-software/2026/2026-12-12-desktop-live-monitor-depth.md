---
id: RPSW-20261212-009
date: 2026-12-12
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - desktop-console
  - hmi-web
  - sender-diagnostics
tags:
  - browser-ui
  - live-monitor
  - job-history
  - diagnostics
  - storage-integrity
  - network
  - read-only
related:
  - RPSW-20261212-007
  - RPSW-20261212-008
  - ADR-031
  - ADR-032
---

# Complete desktop live-monitoring depth

## Summary

Expanded `/desktop/` from a basic overview into a complete read-only operations
monitor. It now presents live job metrics, persisted history, sender
release/runtime details, controller/probe state, storage capacity and integrity,
detailed network information, and visibly locked transport controls.

## Reason

The first browser console established the dual-UI and tailnet boundary but
omitted much of the information already available to Converter V2 diagnostics.
That made the browser view less useful than the physical HMI for monitoring.

## Implementation

- Added token-isolated same-origin HMI proxies for fixed sender read routes:
  status, controller, monitor, diagnostics, storage, and storage integrity.
- Expanded the desktop overview with a live metric strip and current-job detail:
  state, profile, bed mode, estimate, elapsed time, progress, revision, size,
  line count, immutable hash, and timestamps.
- Added persisted job history from diagnostics, with state/mode/revision/lines
  and created/started/finished timestamps.
- Added controller-probe state, sender build/runtime/architecture/uptime,
  storage capacity/quota/quarantine, and read-only integrity inspection.
- Expanded Wi-Fi/Ethernet data to include profile, mode, every IPv4 address,
  gateway, and carrier where available.
- Added disabled Start/Pause/Stop controls with the authoritative reason that
  sender hardware authority remains false.
- Diagnostics refresh after live sender events and through the global refresh
  control.

## Verification

- HMI Python tests: `17/17`.
- Touch HMI smoke: passed.
- Expanded desktop browser smoke: passed.
- JavaScript parse and release build checks: passed.
- Clean HMI OTA `0452163d-20261213032455` activated with rollback
  `c0cc8929-20261213031921`. Archive SHA-256:
  `cec037b91bb2632866a557e755b9e56f8e7887856aae5bb5e00252b40668dad9`.
- Through the tailnet, touch/desktop, sender diagnostics, storage, integrity,
  and settings paths all returned HTTP `200`.
- Axe/browser verification showed live sender build `4209fb12-20261213023344`,
  controller `Idle`, hardware authority locked, runtime `.NET 10.0.16` on
  Arm64, `0 / 64` jobs, `256.0 MiB` quota, `1.33 GiB` filesystem free,
  `All valid` integrity, Wi-Fi profile/gateway/address, and Ethernet no cable.
- Jobs and Diagnostics views rendered persisted-history, controller/probe,
  configuration, integrity, and support boundaries with no browser console
  errors.

## Struggles and rejected approaches

- Copying the full touch UI into the browser was rejected because it defeats the
  purpose of a separate desktop workflow.
- Enabling transport controls to make the browser feel complete was rejected;
  hardware authority remains false.
- Proxying raw G-code or arbitrary sender paths was rejected. Only fixed JSON
  read routes and the bounded preview remain available.

## Risks and follow-up

- Jobs and progress are accurate only when the sender/transport publishes them;
  the mock sender does not fabricate progress.
- Camera remains a placeholder until ESP32-P4 bring-up.
- A future motion-control surface must continue to use the one sender/safety
  supervisor.

## Files

- `hmi/server.py`: fixed sender read proxies.
- `hmi/desktop/desktop.js`, `desktop.css`: expanded monitor.
- `hmi/tests/test_monitor_proxy.py`, `hmi/tests/desktop_smoke.cjs`: coverage.
- `hmi/README.md`, `docs/integration/INTERFACES.md`, `ADR-032`: current contract.
