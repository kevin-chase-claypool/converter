---
id: WSW-20261216-001
date: 2026-12-16
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: superseded
components:
  - tools/make_cmyk_fixed_angle_same_pen_check.py
  - software/tests/test_cmyk_fixed_angle_same_pen_check.py
tags:
  - cmyk
  - fixed-angle
  - registration
  - diagnostic
  - pen-offset
  - reach
related:
  - ADR-100
  - WSW-20261215-015
  - WSW-20261216-002
---

# Add a one-pen fixed-angle geometry diagnostic (continuous-job control)

> Superseded for production diagnosis by `WSW-20261216-002`. The single file
> below measured a continuous job only; it did not execute a full retract and
> G53 park between angle passes, so it did not reproduce the production
> multi-file lifecycle.

## Summary

Added one small G-code program that uses a single 0.95 mm black pen to test
the production fixed bed angles without yellow or per-pen offsets. It prints
four concentric eight-station cross rings—Y at 22.5 degrees/r169 mm, C at
45 degrees/r156 mm, M at 67.5 degrees/r143 mm, and K at 0 degrees/r130 mm—on
one unchanged 15-inch sheet after one `G65 P113`.

## Reason

The `fam5` manifest proves only that the commanded registration crosses shared
bed coordinates; it records zero pen offsets and leaves physical overlay
pending. Its NE and SE close-ups also contain no fiducials and show different
intentional Wave coverage, so they cannot distinguish rigid layer
misregistration from expected channel-content differences. Another full
yellow pass would add cost without separating:

- fixed-angle mechanics,
- pen-tip offsets,
- compensation projection, or
- channel artwork coverage.

With one pen and identity bed compensation, four concentric rings directly
measure raw translation, radius, and rotation at the production parked angles.

## Implementation

- `tools/make_cmyk_fixed_angle_same_pen_check.py` emits one G-code file with
  common `G54 X0 Y0 A0`, the production `12.03324` motor-degree/bed-degree
  ratio, a return to common A0 between rings, and X/Y-only drawing. It emits
  32 crosses, 64 five-millimetre arms, normal M3/M5 plus P115 handshakes, and
  the usual full-retract park.
- Ring radii differ by 13 mm so the four fixed angles remain unambiguous in a
single overhead photograph. The outermost centreline radius is 171.5 mm;
including the 0.475 mm pen radius gives 171.975 mm, inside the 177.8 mm
radius of the 14-inch printable circle.
- `software/tests/test_cmyk_fixed_angle_same_pen_check.py` verifies the angle
commands, ring counts, five-millimetre arms, no drawing-time A movement, and
reach margin.

## Verification

- Generator reports `4` rings, `32` crosses, and `64` strokes.
- `python tools\check_gcode_motion.py
  samples\gcode\cmyk-fixed-angle-same-pen-check.gcode --strict` passes.
- The new `unittest` module passes `3/3`.
- This is software geometry verification only, not the physical result below.
- Physical result for the continuous job: the operator printed all 32 crosses with one black pen after
  `G65 P113`. Photo analysis found fitted radii within `0.033 mm`, pairwise
  rotations within `0.093 deg`, Y-vs-C centre difference `0.125 mm`, and
  largest pairwise centre difference M-vs-K `0.602 mm`. This clears the
  continuous-job angle mapping only; it does not include the per-file park.
  See
  `docs/report/lab-notes/2026-12-16-cmyk-fixed-angle-same-pen-check.md`.

## Struggles and rejected approaches

- Repeating the `fam5` artwork with one pen would still mix the 176 mm
  row-locked compensation projections and would consume substantial nib life.
- Four separate files using the existing `cmyk-pen-alignment.gcode` stay at
  A0 and do not test the production fixed angles.
- Adding labels or dense station groups would add pen cycles without improving
  the center/radius/rotation measurement.

## Risks and follow-up

The operator identified the missing production lifecycle: every color file
ends with full retract and `G53 X-10 Y-436 (park home)` before the next file
re-enters G54. This continuous test stayed near the origin and unwound A0, so
it cannot clear the park/return path. Use `WSW-20261216-002` and the four-file
inter-file-park set on the same sheet.

## Files

- `tools/make_cmyk_fixed_angle_same_pen_check.py`: generator.
- `samples/gcode/cmyk-fixed-angle-same-pen-check.gcode`: historical
  continuous-job file, removed when superseded by `WSW-20261216-002`.
- `software/tests/test_cmyk_fixed_angle_same_pen_check.py`: geometry tests.
- `software/README.md`: diagnostic index entry.
- `docs/project/ENGINEERING_LOG.md`: session record.
