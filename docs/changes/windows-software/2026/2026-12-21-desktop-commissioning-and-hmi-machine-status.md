---
id: WSW-20261221-017
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
  - hardware
status: verified
components:
  - v2/src/ConverterV2.Host
  - v2/src/ConverterV2.Sender.Client
  - v2/src/ConverterV2.Sender.Service
  - hmi/app.js
tags:
  - converter-v2
  - hmi
  - commissioning
  - p113
  - p116
  - machine-status
  - live-position
  - sender
related:
  - RPSW-20261221-011
  - RPSW-20261221-008
  - docs/integration/SENDER_SUPERVISOR_API.md
---

# Add desktop commissioning and live HMI machine status

## Summary

Converter V2 Device now exposes explicitly confirmed Home & Register and Pen
Up & Park commissioning commands. The Sender monitor and HMI now carry live
controller state, freshness, position, and active operation so long P113,
P116, and print operations are visibly BUSY instead of appearing idle or
blank.

## Reason

The wireless print passed only after external API setup: restart clears
volatile safety evidence, the desktop had no commissioning controls, and the
HMI showed only sender job metadata. During P113 the single transport command
gate intentionally blocks new status polls, so the HMI saw stale/probe
disconnected data with no indication that a macro was running.

## Implementation

- `HttpSenderApiClient` adds leased Home & Register and Pen Up & Park POSTs
  with exact confirmation headers and a 12-minute per-request timeout, leaving
  the normal 20-second client request limit unchanged.
- Converter V2 Device checks `CanRunCommissioningActions`, hardware authority,
  authenticated sender, Idle state, no active job, and non-busy UI before
  enabling buttons. Each button requires an explicit warning confirmation.
- The Device sidebar contains Home & Register (`G65 P113`) and Pen Up & Park
  (`G65 P116`) controls with operation/result status and refreshes controller
  status/settings afterward.
- `ControllerProbeSnapshot` carries `activeOperation` and
  `operationStartedAt`; real transport sets them for running jobs and
  commissioning macros and clears them on completion/failure/cancel.
- `SenderMonitorSnapshot` now carries `controllerProbe`. Both `/api/v1/monitor`
  and SSE event snapshots are composed with current controller probe data;
  SSE emits when job sequence OR controller state/position/freshness/operation
  changes.
- HMI adds a Machine status card, live DRO values, a persistent state badge,
  and System-status controller fields. A running P113 displays
  `BUSY · Home & Register` even while the command gate makes normal polling
  stale.
- When connected, the HMI banner now reflects the Sender's reported hardware
  authority instead of always claiming it is false, while still stating that
  the HMI proxy itself is monitor-only.
- The v2 branch is reconciled with the Pi's existing two-stage display-power
  feature: Touch-resume splash and Screen power off settings, allowlisted
  ordering, `/api/settings/screen-off` proxying, and the passive `wlopm` /
  `wlrctl` wake service are restored alongside the status work.
- HMI OTA now packages, verifies, installs, enables, health-checks, and rolls
  back `xytheta-display-power.service` and `xytheta-battery-guard.service`,
  their Python helpers, and the `i2c-dev` module-load configuration. This stops
  an OTA from pruning helpers that had been added only to the live Pi release.

## Verification

- .NET Debug and Release suites: **488/488** each; Release build 0
  warnings/errors.
- Client tests assert lease and exact confirmation headers for both routes.
- ViewModel tests assert commissioning is enabled only with authority,
  capability, Idle state, no active job, and authenticated non-busy sender.
- Transport test observes `Home & Register (G65 P113)` active operation while
  a delayed commissioning command is running and null afterward.
- HMI smoke and desktop smoke tests pass, including a stale/disconnected probe
  with active P113 operation and live `X/Y` DRO values. The merged settings UI
  is tested for both inactivity cards and invalid ordering. A connected
  authority-enabled snapshot is also asserted to avoid a contradictory false
  authority banner.
- The full HMI Python suite passes **62/62**, covering sender proxy and
  credential isolation, network status, screen-off settings, display
  timeout/wake/fullscreen repair, battery hysteresis/fail-closed policy,
  camera relay behavior, and Ethernet-profile contracts.
- Live OTA release `78468286-dirty-20261221230542` activated from archive
  SHA-256 `a4831890649292d2b7aa5b34bb281e94e6b67cc5ca414d156100c4ba3d39c9da`.
  HMI web/settings/camera/display-power/battery-guard and Sender services were
  active; the two helper units were enabled, `/api/settings/screen-off`
  returned `30`, and the battery guard reported a valid 77.16% snapshot.
- Loopback `/api/sender/monitor` reported live `grblhal-telnet`,
  Connected/Idle/fresh with `X=-10,Y=-436,Z=0,A=34654.984`. Native browser
  review of the deployed HMI showed `IDLE · LIVE`, the Machine status card,
  and persistent DRO `X -10.000 / Y -436.000 / Z 0.000 / A 34655.0`.

## Struggles and rejected approaches

Extending only the P113 HTTP timeout was rejected because the Host also had a
20-second HttpClient timeout. Showing only `Disconnected/stale` was rejected
because it was technically true but hid the cause; the explicit active
operation explains why the single session is not polling.
The live HMI release was also found to contain two manually added helper
scripts and units that were absent from its SHA-256 manifest and OTA payload.
Deploying only the status merge would therefore have broken screen wake and
the battery cap on restart or reboot, so those existing features were recovered
from `main` and added to the v2 OTA boundary rather than copied ad hoc again.
The first live visual check found the connected banner still hard-coded
`Hardware authority remains false` beside a status card reporting true; that
stale string was replaced with Sender-reported state plus the accurate
monitor-only proxy boundary.

## Risks and follow-up

- Live OTA visual review was performed at Idle; no new motion macro was run
  during this HMI-only deployment. Active P113/P116 BUSY rendering is covered
  by real-transport tests and the HMI DOM suite rather than another physical
  macro run.
- The desktop commissioning buttons require the deployed environment to keep
  hardware authority, runtime controls, and commissioning enabled; evidence
  still defaults empty after restart and gates job Start.
- Reconnect and flow-control streaming remain open.

## Files

- `v2/src/ConverterV2.Sender.Client/SenderClientContracts.cs` and
  `HttpSenderApiClient.cs`: commissioning methods and long-request timeout.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs`,
  `DeviceSendChoice.cs`, `MainWindow.xaml`, and `MainWindow.xaml.cs`:
  guarded desktop controls.
- `v2/src/ConverterV2.Sender.Core/GrblHalProbeContracts.cs`,
  `SenderContracts.cs`, `GrblHalControllerTransport*.cs`, and
  `v2/src/ConverterV2.Sender.Service/Program.cs`: active operation and monitor
  composition.
- `hmi/app.js` and `hmi/tests/smoke.cjs`: live machine status.
- `hmi/pi/xytheta-settings-service.py`, `hmi/server.py`, and
  `hmi/tests/test_settings_service.py`: screen-off setting and fixed proxy.
- `hmi/pi/xytheta-display-power.py`, `hmi/pi/xytheta-battery-guard.py`, their
  deploy units/module config, and Python tests restored from `main`.
- `hmi/tools/deploy-rpi4-hmi.ps1` and
  `hmi/deploy/install-hmi-release.sh`: package, verify, activate, health-check,
  and roll back the full live HMI helper set.
- `v2/tests/ConverterV2.Tests`: client, ViewModel, and transport coverage.
