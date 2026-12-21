---
id: RPSW-20261221-004
date: 2026-12-21
category: rp23cnc-software
affected_categories:
  - rp23cnc-software
  - hardware
status: verified
components:
  - RP23CNC/RP23U5XBB V1.01
  - firmware/grblhal/config/machine-settings.md
tags:
  - grblhal
  - inputs
  - pn
  - z-limit
  - a-limit
  - settings
  - tooth-skip
  - commissioning
related:
  - RPSW-20261221-003
  - docs/report/lab-notes/2026-12-21-controller-input-map-and-settings-readback.md
---

# Record controller input mapping and selected tooth-skip settings

## Summary

A read-only `$I`, `$$`, `$pins`, and `?` capture confirmed that the live
`Z` and `A` status letters come from the RP23U5XBB Z-min and A-min limit
inputs. It also recorded the operator-selected motion settings being used to
address tooth skipping. Those values are intentional and are not to be
reverted automatically.

## Reason

The sender had begun rejecting the historical `Pn:ZA` baseline before any
commissioning motion. The diagnostic needed to identify the actual mapped
inputs and capture the current motion configuration before deciding whether
that baseline could be accepted.

## Implementation

No code or controller configuration changed. The operator clarified that the
current `$1=25`, `$37=10`, `$21=1`, and `$121=300` selection was made in
response to tooth skipping. The read-only capture is recorded in the lab note
and the current-state machine settings document now distinguishes this
operator-selected baseline from the earlier holding-torque and rate settings.

## Verification

- `$pins` mapped Probe to GPIO 7, X-min to GPIO 6, Y-min to GPIO 5, Z-min to
  GPIO 4, and A-min to GPIO 3.
- Live settings reported `$5=0`, `$18=0`, and `$21=1`.
- Raw status remained Idle, zero position, and `Pn:ZAP`.
- Historical successful X/Y homing and probe captures also contained the
  steady `Pn:ZA` baseline, establishing that `Z`/`A` assertion is not new.
- The live controller reports `$1=25`, `$37=10`, `$21=1`, and `$121=300`;
  the operator confirmed these changes were intentional tooth-skip
  mitigation, not accidental drift.
- No motion, macro, reset, setting write, or deployment was performed.
- The temporarily stopped Pi sender was restored and verified active in
  mock/read-only mode.

## Struggles and rejected approaches

Automatic acceptance of `ZA` was not treated as safe merely because prior
homing succeeded: those runs used disabled hard/soft limits, whereas the live
controller reports hard limits enabled. Reverting the current motion settings
to earlier values was explicitly rejected because the operator selected them
to address tooth skipping.

## Risks and follow-up

- Preserve the operator-selected settings. Record the tooth-skip before/after
  result and update the accepted baseline after physical validation rather
  than silently restoring older values.
- The earlier `$1=25` build produced holding-torque-related registration
  creep; the current combination must be qualified on the intended loaded
  test before production use.
- Resolve hard-limit handling of the steady Z/A baseline before commissioning
  motion.
- Decide whether the exact `Pn:ZA` baseline should be configured explicitly
  in the sender rather than hard-coded.

## Files

- `docs/report/lab-notes/2026-12-21-controller-input-map-and-settings-readback.md`:
  complete query evidence and selected-settings comparison.
- `firmware/grblhal/config/machine-settings.md`: operator-selected live
  readback and validation boundary.
- `firmware/README.md`: current motion-lock and verification warning.
- `docs/hardware/WIRING_TABLE.md`: observed Z/A baseline and GPIO mapping.
- `docs/project/ROADMAP.md` and `docs/project/ENGINEERING_LOG.md`: next
  decision and session evidence.
