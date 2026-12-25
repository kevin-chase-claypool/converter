---
id: RPSW-20261224-001
date: 2026-12-24
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
status: implemented
components:
  - v2/src/ConverterV2.Sender.Core/GrblHalTelnetClient.cs
  - v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs
  - v2/tests/ConverterV2.Tests/ControllerCommissioningTests.cs
tags:
  - sender
  - grblhal
  - commissioning
  - p113
  - p100
  - home-register
  - telnet
  - timeout
related:
  - RPSW-20261221-007
  - WSW-20261224-004
---

# Keep Sender commissioning connected through status-report gaps

## Summary

The Sender now waits through long pauses in grblHAL realtime status replies
during commissioning macros instead of throwing the normal one-second poll
timeout. This keeps one TCP session and the controller macro alive for the
full `G65 P113` sequence, including the post-index return to the bed centroid,
deferred G54 X/Y update, and final pen-at-center `G0 X0 Y0 A0`.

## Reason

The operator ran Home & Register from Converter V2 and reported that after
the index it did not return to the centroid or apply the pen offset as the HMI
route normally does.

Live evidence after the run:

- Pi Sender journal showed two
  `POST /api/v1/controller/home-register` requests at 18:17:42 and 18:18:36.
  Both ended in `System.TimeoutException: No grblHAL status arrived from
  10.10.10.2:23.` after 4.77 s and 8.67 s respectively.
- Each timeout was followed by `Connected real grblHAL transport`, showing the
  connection had been dropped and reopened.
- The controller was left fresh Idle but stationary at
  `MPos X=-10.500 Y=-223.888 Z=0 A=17782.667`. X still equals the outer
  indexing station (`outer_machine_x=-10.5`) and the cached G54 work offset
  was still the earlier frame, not the new registration frame.
- `P100.macro` is correct and ends with `outer magnet registered as G54 A0`,
  `G53 G1 X<centroid_x> Y<centroid_y>`, the `G10 L20 P1 X/Y` work-offset
  write, and `G54 G90 G0 X0 Y0 A0` before `P113 HOME + REGISTER wrapper
  complete`. The interrupt occurred before those final stages.

Root cause: the new live-position polling feature used the normal
`GrblHalProbeOptions.StatusTimeoutMs` of 1,000 ms while executing a long
expression macro. Homing/indexing can legitimately produce no realtime status
line for several seconds. `PollStatusAsync` threw, the commissioning wait
exited its `finally` block, and the transport's normal poll loop timed out and
reconnected, interrupting the controller macro halfway through.

## Implementation

- `GrblHalTelnetClient.PollStatusAsync` accepts an optional per-call
  `statusTimeoutMs`; ordinary status polling keeps its existing configured
  one-second bound.
- The commissioning completion loop computes a timeout up to 30 seconds per
  status read, bounded by the remaining overall commissioning deadline.
- A `TimeoutException` from that read is tolerated inside the commissioning
  loop: the transport stays connected, drains any protocol messages received,
  and continues polling until either the exact controller completion
  acknowledgement plus two Idle reports arrive or `CommissioningTimeoutMs`
  expires.
- Error/alarm lines still propagate immediately. Completion evidence is still
  recorded only for the exact action acknowledgement and Idle status. No
  macro command, controller setting or Pi Sender environment value changed.

## Verification

- Added
  `Commissioning_tolerates_status_gaps_longer_than_normal_poll_timeout`:
  normal status timeout 500 ms, `G65 P113` acknowledgement delayed 700 ms,
  status replies delayed 800 ms, commissioning deadline 4 s. The action
  completes with the wrapper acknowledgement, homed/registered/pen-clear
  evidence, Idle state and no active operation.
- Full Debug and isolated Release .NET suites pass **529/529**, zero failed,
  zero skipped; both builds completed with zero warnings and errors.
- Sender OTA `846d121f-dirty-20261225002742` installed and active as PID
  `17148`, `NRestarts=0`; archive SHA-256
  `0e70f4b8255793de0425512441d4e1aac9e7147e564044303b3a939c52b62351`.
  Rollback remains `0a3cb029-20261223180728`; the preserved
  `/etc/converter-v2/sender.env` still reports real grblHAL transport,
  hardware authority, runtime controls and commissioning enabled with `ZA`
  baseline.
- Post-deploy `/healthz` reports `serviceMode=grblhal-telnet`, hardware
  authority true, controller fresh Idle, commissioning capability true, no
  active job and no error.
- Physical re-run of `G65 P113` after this fix remains the acceptance step.
  No macro was clicked and no motion was commanded during this change; the
  controller remains at the interrupted intermediate position until the
  operator reruns Home & Register from a clear, supervised bed.

## Struggles and rejected approaches

- Increasing the global `StatusTimeoutMs` was rejected because normal motion
  and probe polling should still detect a dead controller promptly; only
  commissioning needs tolerance for macro status gaps.
- Treating the timeout as harmless was rejected: the observed reconnect and
  interrupted intermediate position show it prevents the rest of P100 from
  completing.
- Editing `P113.macro` or `P100.macro` was rejected because the controller
  macro already contains and historically completed the centroid return and
  offset registration. The defect was in the Sender's wait/reconnect path.

## Risks and follow-up

- The fixed Sender was deployed but the full physical macro has not yet been
  rerun. Observe the controller progress and final G54 frame on the next
  supervised Home & Register attempt.
- A status gap longer than 30 seconds still does not advance live position
  until the controller replies, but the overall commissioning wait remains up
  to 12 minutes and will now tolerate repeated bounded gaps without
  reconnecting.
- Sender `_workCoordinateOffset` is refreshed before commissioning, not after
  the macro changes G54. The next post-macro status refresh should be
  improved separately so the UI work-position frame updates immediately after
  registration; this did not cause the missing physical centroid return.

## Files

- `v2/src/ConverterV2.Sender.Core/GrblHalTelnetClient.cs`: optional status
  read timeout.
- `v2/src/ConverterV2.Sender.Core/GrblHalControllerTransport.Commissioning.cs`:
  bounded gap-tolerant commissioning polling.
- `v2/tests/ConverterV2.Tests/ControllerCommissioningTests.cs`: delayed-status
  regression and configurable test transport.
- `v2/README.md`: current commissioning wait behavior.
- `docs/project/ENGINEERING_LOG.md`: diagnosis, fix and OTA deployment.
