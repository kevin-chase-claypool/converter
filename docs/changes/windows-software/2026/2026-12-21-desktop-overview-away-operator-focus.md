---
id: WSW-20261221-020
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: implemented
components:
  - hmi/desktop/desktop.js
  - hmi/desktop/index.html
  - hmi/desktop/desktop.css
tags:
  - converter-v2
  - hmi
  - desktop
  - overview
  - remote-monitoring
  - live-preview
  - print-progress
related:
  - WSW-20261221-017
  - WSW-20261221-019
  - hmi/README.md
---

# Focus the desktop Overview on away-operator print status

## Summary

The `/desktop/` Overview is now a remote operator dashboard. It leads with
whether the machine is printing normally, paused, faulted, complete, or idle,
then shows the current print with elapsed time, remaining time, projected
finish, estimated total, and the live X/Y progress preview. Technical sender,
storage, probe, and network details remain available in their dedicated tabs.

## Reason

An operator away from the plotter needs to answer three questions quickly:
is the print still healthy, how far along is it, and does anything need
attention? The previous Overview mixed those answers with sender build,
authority flags, runtime, storage capacity, probe endpoints, network details,
monitoring-boundary prose, and disabled Start/Pause/Stop buttons.

## Implementation

- Added an **Operator summary** banner with normal, waiting, warning, and fault
  states. It distinguishes active print, feed hold, fault/interruption, stale
  telemetry, commissioning operations, completed jobs, staged-only jobs, and
  no current job.
- Replaced the technical top metrics with **Print status**, **Job**,
  **Progress**, **Elapsed**, and **Remaining**.
- Replaced the dense job card on Overview with **Current print**: job name,
  state, elapsed, estimated total, projected finish, concise progress, and the
  live inline SVG preview with red position marker/completed trail.
- A machine camera card appears on Overview only when the camera is enabled;
  ready cameras show the view, enabled-but-unavailable cameras show a warning,
  and the default disabled camera is omitted.
- Removed runtime, storage, storage integrity, probe, network, authority,
  sender-build, monitoring-boundary, file-hash, and disabled-control clutter
  from Overview. Those details remain in **Jobs**, **Network**, **Diagnostics**,
  Camera, and touch/System views.
- Desktop rendering now caches unchanged regions. Position/clock ticks update
  elapsed/remaining/finish text and the live SVG in place, while transient
  Run/Idle controller gaps do not rebuild the page.

## Verification

- Desktop browser smoke passes with explicit assertions that Overview contains
  the operator summary, print metrics, current-print card, estimated total,
  projected finish, and live preview while excluding the former technical
  runtime/storage/probe/network/monitoring cards.
- Existing Jobs, Network, Diagnostics, Camera, YCKM queue, and read-only policy
  checks continue to pass.
- Both touch and desktop HTML load the allowlisted live-preview module.
- This change is queued for HMI restaging; the active print and current Pi
  release are untouched.

## Struggles and rejected approaches

Keeping technical diagnostics collapsed below Overview was rejected because
it would preserve the same cognitive load and long page. Reusing the dense
Jobs `jobCard` was rejected because revision, hash, byte size, file records,
and locked controls are maintenance data rather than away-operator status.

## Risks and follow-up

- Remaining time is `estimatedDurationSeconds - elapsed` only for an active
  job with a reported estimate. If the estimate is absent, it says
  **Unavailable**; if elapsed exceeds it, it says **Estimate reached** without
  fabricating a percentage.
- Transport progress percentage is still unavailable; **Live path** and the
  completed red trail communicate observed progress until the Sender exposes
  per-command progress.
- Desktop visual review on the physical/tailnet wide layout should follow the
  next OTA.

## Files

- `hmi/desktop/desktop.js`: operator summary, focused metrics/current-print
  card, optional camera card, in-place clock updates, and lighter snapshot
  rendering.
- `hmi/desktop/index.html`: loads the shared live-preview module.
- `hmi/desktop/desktop.css`: overview banner, live preview, and responsive
  layout styles.
- `hmi/tests/desktop_smoke.cjs` and `hmi/tests/test_monitor_proxy.py`: focused
  Overview and asset-loading coverage.
