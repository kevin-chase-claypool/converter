---
id: WSW-20261222-025
date: 2026-12-22
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - v2/src/ConverterV2.Sender.Core
  - v2/src/ConverterV2.Sender.Service
  - v2/src/ConverterV2.Sender.Client
  - v2/src/ConverterV2.Host
  - hmi/app.js
  - hmi/desktop/desktop.js
  - hmi/eta-estimator.js
  - hmi/server.py
tags:
  - converter-v2
  - cmyk
  - pen-change
  - pause-after-stroke
  - phase-eta
  - package-eta
  - sender
  - hmi
  - reconnect
  - storm
related:
  - ADR-111
  - ADR-110
  - WSW-20261222-024
---

# Add sequential pen changes, boundary pause, and phase-aware ETA

## Summary

CMYK packages can now pause after each verified, parked channel and ask for
exactly one next pen: Cyan after Yellow, Magenta after Cyan, then Black after
Magenta. Sender keeps registration across the confirms. Every UI also exposes
**After stroke**, which waits for the next acknowledged pen-clear instead of
interrupting motion, and shows phase-aware print ETA plus whole-package motion
remaining.

## Reason

The package already enforced Y → C → M → K and preserved Home & Register across
channels, but did not pause for a physical pen swap. Showing all color prompts
at once would not tell the operator which pen to install next. A normal feed
hold can stop the planner mid-stroke, and the existing acknowledgement/rate
telemetry did not distinguish drawing, travel, pen, and dwell work well enough
for useful remaining-time estimates.

While staging with the controller intentionally unreachable, Sender startup
exited on the failed initial connection and OTA rolled back. During final
review, an established connection drop was also found to leave a dead client
attached, preventing the new monitor retry loop from reconnecting.

## Implementation

- Added package `penChangeMode` (`Automatic` default, `Manual`), included mode
  in package identity, persisted it, and preserved it on reprint.
- Converter V2's Device CMYK checkbox **Pause for pen change between
  Y → C → M → K** defaults on. Manual completion parks the channel, clears
  automatic continuation, keeps registration, and exposes
  `AwaitingPenChange` with one `currentChannel`. Phone, desktop, and embedded
  cards show **Confirm pen change · Start C/M/K** and one color label.
- Added `POST /api/v1/controller/runtime/pause-after-stroke` and the fixed
  same-origin HMI proxy route. The real transport accepts it only for a Running
  program containing M5 followed by G65 P115 Q0/Q1, sets a Sender-owned gate,
  continues through the current stroke, and holds before the next line only
  after the acknowledged clear boundary. Resume releases the same gate; Stop
  cancels it through the existing controlled-stop path.
- Added per-command-kind total/completed/sample counts and exponentially
  weighted acknowledgement latency for Draw, Travel, Tool, Dwell, and Other.
  Phone and desktop ETA helpers derive phase remaining time, blend it with the
  calibrated plan, and estimate package motion from live ETA, stored planned
  duration, or measured completed-channel timing. Manual waits are excluded.
- Initial controller connection failure now leaves Sender healthy for monitor
  retry. An established poll failure cancels the active stream, invalidates
  evidence, detaches/disposes the dead client, and allows loopback-tested
  reconnect without auto-resume.

## Verification

- Full Debug and isolated Release .NET suites: **522/522 passed**, zero
  warnings/errors in the changed projects.
- New reconnect regression proves a connected fake grblHAL session whose
  status link closes is disposed and reconnected as connection 2.
- Phone and desktop Node smoke, syntax, ETA-estimator, and WebGL renderer checks
  passed; HMI Python passed **78/78**.
- The first Sender OTA attempt rolled back because startup controller connect
  timed out while the plotter was off. After non-fatal startup was added, the
  corrected OTA health passed with zero service restarts and `Disconnected`
  hardware observation.
- After the storm power-up, `converter-machine-eth0` had physical carrier but
  remained inactive because `autoconnect=false`. The existing profile was
  activated without edits; `eth0` received `10.10.10.10/24`, the machine route
  used `eth0`, and the Wi-Fi default route remained intact. Sender reached
  Connected/fresh Idle with hardware authority enabled.
- Clean Sender OTA `0a3cb029-20261223180728` (PID `2227`, `NRestarts=0`,
  archive SHA-256
  `58ff7582088a15a28bbb82ce0e467a837c9f06de38ae3d289c44ad7ac87530a8`,
  rollback `514cd54f-dirty-20261223021152`) passed install/health gates.
  Clean HMI OTA `0a3cb029-20261223180914` (PID `2654`, `NRestarts=0`, archive
  SHA-256
  `8638ebe71333f4bbcfecb75a882d3b51070efe19ee868540dfd48f849943aee0`,
  rollback `514cd54f-dirty-20261223021324`) also installed. One installer
  curl probe timed out after receiving data; independent page, script, policy,
  monitor, and service checks all passed.
- Both phone and desktop documents request `20261222-smartops`; served scripts
  passed the sequential prompt, `pause-after-stroke`, and phase/package ETA
  marker checks. Runtime and commissioning proxy policy both remain enabled.
  No active job/operation or queued package existed and no motion was sent.
- Windows Converter Release rebuilt with zero warnings/errors and was launched
  as Host PID `36516`; the process is responding and inherited the updated
  Device controls.

## Struggles and rejected approaches

- The first OTA failure was a startup exception, not an install/checksum
  fault. Keeping the service alive and retrying from the monitor fixed the
  initial-link case.
- The first retry implementation checked only `_client is not null`; after a
  live connection dropped, that condition still returned without opening a
  new session. Final cleanup now detaches the dead client before the next
  retry.
- A realtime feed hold was rejected for **After stroke** because it can freeze
  grblHAL planning mid-motion. The approved stop point is the already
  acknowledged M5/P115 clear boundary.
- Advancing automatically after a manual prompt or displaying C, M, and K
  prompts together was rejected. Only the next physical pen is presented, and
  registration is retained.

## Risks and follow-up

- The plotter is powered and Sender observes it Connected/fresh Idle, but no
  homing, macro, package print, physical pen change, boundary pause, reconnect
  drop, or ETA accuracy check was performed after deployment.
- The reconnect cleanup is covered by loopback regression and deployed; a
  physical Ethernet drop was not intentionally induced during this verification.
- Command-phase classification is coarse: all M3/M5/P115 commands are Tool,
  and G53 park is Travel. Early estimates may report pending until each
  remaining phase has acknowledgement samples; manual pen-change time is
  intentionally not projected.
- CMYK manifest planning durations are still not carried into package upload;
  future-channel ETA falls back to measured completed-channel timing.

## Files

- `v2/src/ConverterV2.Sender.Core/{IControllerTransport,GrblHalControllerTransport,GrblHalProbeContracts,ControllerSettingsContracts,WorkQueueContracts,IWorkQueueStore,SenderSupervisor,SenderSupervisor.Controller,MockControllerTransport}.cs`:
  package mode, boundary pause, phase telemetry, reconnect cleanup.
- `v2/src/ConverterV2.Sender.Service/{Program,ControllerProbeMonitor}.cs`:
  fixed route, non-fatal startup, retry loop.
- `v2/src/ConverterV2.Sender.Client/{HttpSenderApiClient,SenderClientContracts}.cs`:
  pause-after-stroke call and package mode upload identity.
- `v2/src/ConverterV2.Host/**` and matching `v2/tests/ConverterV2.Tests/**`:
  default-on manual checkbox, Device control, ETA/package/state coverage.
- `hmi/{app,desktop/desktop,eta-estimator,operator-controls}.js`,
  `hmi/server.py`, styles/pages, and Node/Python tests: sequential prompts,
  After stroke, phase/package ETA, cache-busted assets.
- `docs/decisions/ADR-111-manual-pen-change-and-boundary-pause.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`,
  `docs/integration/INTERFACES.md`, `docs/project/ROADMAP.md`,
  `hmi/README.md`, `hmi/deploy/OTA.md`, `software/README.md`, `v2/README.md`,
  `v2/deploy/rpi4/README.md`, and the Sender/Client READMEs.
