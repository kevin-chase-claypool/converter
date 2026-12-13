---
id: WSW-20261212-009
date: 2026-12-12
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - converter-v2
  - sender-core
  - sender-service
  - hmi
  - hmi-web-service
  - pi4
tags:
  - sender-monitor
  - hmi
  - sse
  - event-stream
  - read-only
  - bearer-token-isolation
  - systemd-credential
  - reconnect
  - run-view
  - gcode-preview
  - motion-mode
  - bed-registration
  - p100
  - p113
related:
  - WSW-20261212-008
  - ADR-022
  - ADR-025
  - ADR-026
  - ADR-027
---

# Connect the HMI to a read-only sender monitor

## Summary

Added an authenticated sender SSE stream, a token-isolated HMI proxy, and a
live read-only Run view.

The HMI now opens the Run screen when the active job enters `Starting`,
`Running`, or `Held`, restores the latest full snapshot after reconnecting, and
shows the job name, profile, motion mode, revision, state, elapsed time,
optional estimate/progress, and an X/Y path preview.

Each job's existing G-code `bed motion` header selects the registration plan:
`XY only` requires center registration through `P111 + P100 Q3`; `Xθ/Yθ`
requires full registration through `P113` (`P111 + P100 Q0`). No new macro is
introduced, and the locked Q3 remains locked.

## Reason

The sender had persistent job state but the HMI had no way to see it without
placing the bearer token in browser code. That would also fail for a remote
browser because `127.0.0.1:8767` would refer to the laptop.

Operators also need the display to behave like the RatRig HMI when a print
arrives: upload alone is insufficient, but a real start transition should open
a print-specific screen. The screen must remain honest when progress or
calibrated duration is unavailable.

XY-only and Xθ/Yθ programs have different registration requirements. Deriving
that requirement from the generated G-code prevents the HMI from asking for an
unneeded A index or omitting it on a rotating-bed job.

## Implementation

- Added `SenderMonitorSnapshot`, process stream ID, event sequence, event kind,
  and timestamp.
- Added `/api/v1/monitor` and authenticated `/api/v1/events` SSE routes.
- SSE sends the latest complete snapshot immediately on every reconnect, then
  live updates and ten-second keepalives.
- Added `/api/v1/jobs/{id}/preview.svg`, generated locally from the immutable
  uploaded G-code with escaped job metadata and bounded path complexity.
- Persisted optional estimated duration plus started/finished timestamps;
  manifest schema advanced to version 3 while retaining version-1/2 reads.
- Added `X-Estimated-Duration-Seconds` to upload; values are bounded to one week.
- Parsed `XYOnly` and `XThetaYTheta` from the existing converter `bed motion`
  header at upload and during old-manifest reload.
- Replaced the static HMI web command with `hmi/server.py`, which serves only
  the HMI files and proxies fixed read-only sender paths.
- Passed `/etc/converter-v2/sender.env` through systemd `LoadCredential`; the
  proxy parses and injects the bearer token upstream without emitting it.
- Added same-origin `sender-client.js` EventSource handling and reconnect state.
- Added live HMI status, latest/active job display, automatic Run navigation,
  elapsed timer, unknown-progress treatment, path preview, and state-specific
  Held/Faulted/Interrupted/Stopped messages.
- Added mode-specific registration requirements using existing
  `P111`/`P100 Q3` and `P113` macros. Q3 remains explicitly marked locked.
- Changed the kiosk source URL from forced demo mode to the live monitor.

## Verification

- Release/Debug build passed with zero warnings and errors.
- xUnit v3/MTP passed `57/57`.
- Node HMI smoke passed offline/read-only gates, all 16 pages, live snapshot
  restore, upload non-navigation, one-time Start/Run navigation, transport
  lockout, X/Y preview state, and both registration plans.
- Python HMI tests passed `8/8`, including token injection/absence, fixed
  preview route, source-file denial, loopback sender enforcement, and systemd
  credential parsing.
- Local sender HTTP verification passed:
  - `serviceMode=mock` and `hasHardwareAuthority=false`;
  - uploaded XY-only job reported `motionMode=XYOnly` and estimate `95 s`;
  - monitor sequence advanced;
  - preview returned `200 image/svg+xml` with a draw path;
  - SSE returned `200 text/event-stream` with `sender-state` and snapshot data;
  - the token was absent from the preview response.
- Pi deployment passed:
  - sender OTA `ca508a95-20261213014019` active/enabled with
    `hardwareAuthority=false`;
  - HMI files and units were preceded by a root-only backup at
    `/var/backups/xytheta-hmi/task5-20261213014112`;
  - the first cutover automatically rolled back after a deployment-script-only
    invalid curl flag; a corrected retry passed;
  - `xytheta-hmi-web.service` active/enabled with `LoadCredential`,
    `PrivateDevices=yes`, and `NoNewPrivileges=yes`;
  - `xytheta-hmi-kiosk.service` active on `http://127.0.0.1:8766/`;
  - loopback SSE returned `event: sender-state`;
  - `/server.py` returned `404`.

## Struggles and rejected approaches

- Giving EventSource the sender bearer token was rejected because browser
  JavaScript, URLs, and logs would become a credential boundary.
- Pointing the browser directly at loopback port `8767` was rejected because it
  would not work through a remote Tailscale browser.
- Replaying a durable event archive was rejected for this stage. A complete
  latest snapshot restores current state across reconnect, sender restart, and
  missed events without adding a persistence subsystem.
- Faking progress from elapsed time was rejected. The mock transport does not
  stream lines, so progress remains explicitly unreported.
- Treating `P113` as the XY-only flow was rejected because it always performs
  the outer A-index registration.
- Adding a new center-only macro was rejected. `P100 Q3` already expresses the
  center-only path, while the reviewed lock on Q3 remains in place.

## Risks and follow-up

- `P100 Q3` is still locked. The XY-only registration page can select the plan
  but cannot execute it.
- The sender still has fail-closed production safety, so real Start/Running
  state remains impossible.
- Progress and calibrated duration depend on future transport/upload metadata.
- The preview is a G-code X/Y trace, not the original SVG, color layers, camera
  image, or final paper result.
- Tailscale Serve for the HMI remains a separate deployment task.
- The HMI web server now needs the sender credential file; a missing or rotated
  token fails its next restart closed.
- Pi root free space is only `228,528,128` bytes (`218 MiB`, 97% used) after
  the new self-contained sender release. The old release is intentionally
  retained for rollback; storage pruning belongs to focused task 9.

## Files

- `v2/src/ConverterV2.Sender.Core/SenderContracts.cs`: monitor, motion-mode,
  duration, and timing contracts.
- `v2/src/ConverterV2.Sender.Core/SenderSupervisor.cs`: event sequence and
  active/latest snapshots.
- `v2/src/ConverterV2.Sender.Core/GCodeJobMetadataParser.cs`: motion-mode
  header parsing.
- `v2/src/ConverterV2.Sender.Core/GCodePreviewRenderer.cs`: bounded SVG path
  preview.
- `v2/src/ConverterV2.Sender.Core/FileSystemJobStore.cs`: schema-v3 metadata
  persistence.
- `v2/src/ConverterV2.Sender.Service/Program.cs`: monitor/SSE/preview routes and
  optional upload estimate.
- `v2/tests/ConverterV2.Tests/SenderMonitorTests.cs`,
  `SenderPersistenceTests.cs`: sender coverage.
- `hmi/server.py`: same-origin static and read-only sender proxy.
- `hmi/sender-client.js`, `hmi/app.js`, `hmi/styles.css`, `hmi/index.html`:
  reconnect, run view, and registration selection.
- `hmi/deploy/*`: credential-backed web service and live kiosk URL.
- `hmi/tests/smoke.cjs`, `hmi/tests/test_monitor_proxy.py`: HMI transport and
  navigation coverage.
- `docs/decisions/ADR-027-sender-monitor-sse-proxy.md`: architectural decision.
- `v2/deploy/rpi4/README.md`, `hmi/README.md`: deployed unit/release evidence.
