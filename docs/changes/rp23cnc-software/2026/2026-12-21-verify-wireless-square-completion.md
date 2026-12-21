---
id: RPSW-20261221-011
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - windows-software
  - hardware
status: verified
components:
  - RPI4-HMI converter-v2-sender.service
  - RP23CNC/RP23U5XBB V1.01
  - samples/gcode/simple-2in-square-letter.gcode
tags:
  - sender
  - grblhal
  - p113
  - p116
  - p115
  - completion
  - drawing
  - wireless
related:
  - RPSW-20261221-010
  - WSW-20261221-016
  - docs/report/lab-notes/2026-12-21-wireless-2in-square-print.md
---

# Verify wireless square completion lifecycle

## Summary

The corrected fixed-A0 2-inch square completed through the real Sender
lifecycle and transitioned automatically to `Completed`. The controller
returned fresh Idle at the measured off-bed G53 park, and the Pi was restored
to no-authority read-only mode.

## Reason

The first live square proved geometry and M5 pen-up but Faulted in the Sender
on the former 10-second timeout and missed the GP2 full retract because the
generated program did not hold Aux0 for three seconds. The corrected release
and regenerated 34-line job needed a complete live verification.

## Implementation

No controller setting or firmware changed. The existing corrected release was
configured with `JobCommandTimeoutMs=30000`,
`JobCompletionTimeoutMs=600000`, exact `ZA` baseline, and active profile
`simple-square-letter-0.15-xy`. P116 confirmed clear/park and the corrected
job was started over the tailnet.

## Verification

- One P113 attempt stopped with controller `error:39` after 20.4 s; the
  subsequent P113 passed in 180.3 s. The exact P100 failure line was not
  captured.
- P116 passed in 17.1 s; Preflight passed; job Ready.
- Corrected 34-line job `038d3fd03cb5-f9df97d3` started at `22:35:43Z` and
  reached automatic **Completed** at `22:36:29Z` (45.6 s).
- Fresh health showed connected Idle, no error, parked at
  `X=-10, Y=-436, A=34654.984`.
- Service restored active `grblhal-telnet` with
  `hasHardwareAuthority=false`, `canStartMotion=false`, and no owner lease.
- Operator visual confirmation: the corrected square looked perfect; after
  printing the pen moved all the way up to the GP2 lift-home limit switch,
  then parked normally.

## Struggles and rejected approaches

Bypassing P113/P116 because the machine was physically homed was rejected
because the Sender's volatile evidence is intentionally cleared on restart.
The failed P113 occurred while paper was installed and the successful repeat
occurred after paper removal, but the operator corrected the causal
interpretation: paper is nonmagnetic and does not affect Hall-effect magnet
detection. The error39 cause remains open.

## Risks and follow-up

- Completed: operator confirmed the corrected physical result, GP2 full
  retract, and final park.
- Investigate the intermittent/unexplained P113 error39 recurrence; do not
  attribute it to paper presence.
- Loaded tooth-skip and long-duration prints remain unqualified.
- Reconnect and character-counting flow control remain open.

## Files

- `docs/report/lab-notes/2026-12-21-wireless-2in-square-print.md`: complete
  live evidence.
- `docs/report/lab-notes/README.md`, roadmap, engineering log, and current
  Sender/deployment documentation: verified result and operating constraint.
