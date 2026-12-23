---
id: RPSW-20261222-003
date: 2026-12-22
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: verified
components:
  - v2/src/ConverterV2.Sender.Core/ControllerSafetyEvidenceTracker.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.cs
  - v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs
  - v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs
tags:
  - sender
  - safety
  - p113
  - registration
  - cmyk
  - package
  - ycmk
  - work-queue
  - converter-v2
related:
  - ADR-110
  - RPSW-20261221-002
  - RPSW-20261222-002
  - WSW-20261222-024
---

# Preserve registration across verified CMYK channels

## Summary

One Home & Register now remains valid across a Y → C → M → K package and
across idle time. Sender no longer expires P113 home/P100 registration/
pen-clear evidence after five minutes, and Converter V2 no longer mirrors a
five-minute countdown that disables Send and print.

Every generated channel still ends with its own M5 pen-clear,
P115-confirmed/commissioning-enabled full retract, measured G53 machine-
coordinate park, and M2. After trusted completion of a registration-preserving
channel, Sender retains the established home/G54 registration and refreshes
pen-clear/parked completion facts, then returns the next channel from park to
G54 center and its fixed A angle without repeating P113.

## Reason

The operator performs Home & Register once because physical homing and the
controller's G54 registration persist while the same controller session stays
healthy. Real CMYK channels can take longer than five minutes, so a wall-clock
expiry caused C to become Blocked with “stale” evidence immediately after Y
completed normally and parked. The same timeout also turned the Converter V2
Home & Register checklist card back to incomplete after five minutes.

Elapsed time alone is not physical evidence that homing or G54 changed. Stop/
reset, alarm/transport fault, disconnect, Sender restart, and programs that
alter homing or work coordinates are the meaningful invalidation boundaries.

## Implementation

- Removed `Sender:Safety:EvidenceMaxAgeMs`, its validation, and the
  `ControllerMachineSafetyStateSource` timestamp-age rejection. Controller
  observation freshness, exact asserted-input baseline, Idle state, configured
  profile, and stored-plan hash verification remain required.
- Retained the volatile evidence ledger and its existing stop/reset, alarm/
  transport fault, disconnect, and Sender-restart invalidation. Starting a job
  clears only optional parked evidence.
- The real transport now implements `IControllerJobCompletionTransport`.
  After the supervisor accepts complete M2/drained/Idle/P115-clear/measured-
  park evidence, `NotifyJobCompletedAsync` refreshes home/registration/clear/
  park continuity when the job used the bounded registration-preserving
  converter command vocabulary. A G10, G28/G30, G92, non-P115 G65, non-G54
  frame, unknown command, or other mutation clears retained evidence.
- Removed Converter V2's five-minute expiry fields, timers, success-countdown
  text, and stale-answer rejection for mirrored commissioning and preflight
  checklist state. The 12-second confirmation-click timeout remains unchanged.
- Kept the native/Python CMYK end sequence unchanged: every channel emits its
  own pen clear, commissioned full retract, G53 park, and M2.

## Verification

- Regression-first real-transport/package test failed before the fix: a
  channel held open past the former evidence age left C `Validated`/package
  `Blocked` with stale home/registration/clear reasons.
- After the fix, the normal channel advances to C without P113; the paired
  `G10 L20` channel still blocks C with missing registration evidence.
- Controller commissioning tests prove valid evidence persists while missing
  profile and tampered-plan checks still block. View-model tests prove the
  checklist stays confirmed after six simulated minutes while the 12-second
  confirmation window still expires.
- Full Release suite passed **516/516** with a clean build; Debug suite passed
  **516/516**.
- Sender OTA `20a30fee-dirty-20261223014008` is active as PID `336232`, with
  rollback `a1951488-dirty-20261223000928` and archive SHA-256
  `9c560b63f215dce171e421e6ea1b2a01f5a3fcb38584400e7dc887bf518b0ab9`.
  It reports `grblhal-telnet`, hardware authority/runtime/commissioning
  capabilities, connected fresh Idle, no active job/operation, and an empty
  queue. The wording-updated HMI release
  `20a30fee-dirty-20261223014358` is active over rollback
  `b2c86c15-dirty-20261223010300` (archive SHA-256
  `d9965320e342e72e101d4e1129ee2295089d994a717084a5741c587c9123264c`) with
  `20261222-packagepark` assets; no motion command was sent.
- After post-OTA verification, Pi `eth0` lost carrier (`NO-CARRIER`,
  NetworkManager `unavailable`) and Sender's last grblHAL status was
  `2026-12-23T01:41:14Z`. Sender/HMI/Tailscale stayed active with no active
  job/operation and an empty queue, but hardware observation is now
  `Disconnected`. The isolated switch/cable/RP23CNC link must be restored and
  the controller rechecked before the physical package acceptance test.
- The obsolete `Sender__Safety__EvidenceMaxAgeMs=300000` line was removed from
  `/etc/converter-v2/sender.env` after a root-only backup at
  `/etc/converter-v2/sender.env.bak-no-evidence-ttl-20261223T0141Z`.
  Excluding that one line, the pre/post SHA-256 was identical; mode remains
  `0600 root:root`.

## Struggles and rejected approaches

- Refreshing evidence only at successful channel completion was rejected as
  incomplete: it fixed continuous packages but still blocked an operator who
  waited five minutes before starting or resuming. The user explicitly
  rejected any five-minute blocker, so both Sender and Converter expiry logic
  were removed.
- Bumping the timeout to a day or week was rejected because it is still an
  arbitrary wall-clock discontinuity.
- Blindly refreshing after any completed file was rejected: a G10/G92/home/
  registration-mutating program invalidates continuity and must require fresh
  commissioning.
- The first integration fixture uploaded identical text for all four channels;
  Sender correctly deduplicated it to one immutable job. Unique channel comment
  lines were added to exercise four distinct jobs. The fake controller's
  delayed-response mode also allowed later command acknowledgements to race
  ahead; the test handler now awaits the delay before acknowledging.

## Risks and follow-up

- Sender restart during OTA cleared all volatile evidence, so the next real job
  still requires one Home & Register before starting. After that one action,
  normal Y/C/M/K channels do not require another.
- The registration-preserving command scan is intentionally conservative. A
  converter job using an unlisted command may complete but clears retained
  evidence and requires fresh commissioning before the next channel.
- No physical package was started by verification. The first long CMYK run
  remains the supervised acceptance test for uninterrupted Y → C → M → K and
  per-channel park behavior.
- Machine Ethernet lost carrier shortly after the Sender/HMI OTA verification.
  This is outside the service transaction; verify switch and RP23CNC power and
  cable before testing motion.
- The already-running Windows Converter V2 process must be restarted after its
  rebuilt Host is installed/launched to replace the old five-minute UI code.

## Files

- `v2/src/ConverterV2.Sender.Core/ControllerSafetyEvidenceTracker.cs`,
  `ControllerSafetyOptions.cs`, and `GrblHalControllerTransport.cs`: persistent
  evidence lifecycle, registration-preserving completion scan, and trusted
  completion notification.
- `v2/src/ConverterV2.Sender.Service/ControllerMachineSafetyStateSource.cs`
  and `Program.cs`: remove age rejection and obsolete configuration validation.
- `v2/src/ConverterV2.Host/ViewModels/MainViewModel.cs` and
  `MainWindow.xaml.cs`: remove mirrored five-minute checklist expiry.
- `v2/tests/ConverterV2.Tests/GrblHalControllerTransportTests.cs`,
  `ControllerCommissioningTests.cs`, `SenderMainViewModelTests.cs`, and
  `SenderApiClientProcessTests.cs`: long-channel continuity, mutation
  fail-closed, persistent checklist, and configuration coverage.
- `docs/decisions/ADR-110-preserve-registration-evidence-across-verified-channels.md`,
  `docs/integration/SENDER_SUPERVISOR_API.md`, `INTERFACES.md`,
  `v2/README.md`, `software/README.md`, Sender service README, and RPi4 deploy
  README: architecture, interface, current behavior, and release evidence.
- `docs/project/ENGINEERING_LOG.md`: milestone and deployment record.
