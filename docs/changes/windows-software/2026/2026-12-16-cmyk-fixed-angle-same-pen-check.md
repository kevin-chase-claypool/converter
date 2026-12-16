---
id: WSW-20261216-001
date: 2026-12-16
category: windows-software
affected_categories:
  - windows-software
  - hardware
status: implemented
components:
  - tools/make_cmyk_fixed_angle_same_pen_check.py
  - samples/gcode/cmyk-fixed-angle-same-pen-check.gcode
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
---

# Add a one-pen fixed-angle geometry diagnostic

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
- This is software geometry verification only; the sheet has not yet been
  printed.

## Struggles and rejected approaches

- Repeating the `fam5` artwork with one pen would still mix the 176 mm
  row-locked compensation projections and would consume substantial nib life.
- Four separate files using the existing `cmyk-pen-alignment.gcode` stay at
  A0 and do not test the production fixed angles.
- Adding labels or dense station groups would add pen cycles without improving
  the center/radius/rotation measurement.

## Risks and follow-up

Run the file once after `G65 P113` with the same black pen installed and no
re-registration between rings. Photograph the whole sheet from directly
overhead. Coincident concentric rings point to pen-tip/compensation/content
effects in `fam5`; angle-dependent centers, radii, or rotations point to
mechanical/registered-frame geometry. Do not change P100 or converter offsets
until that measurement is reviewed.

## Files

- `tools/make_cmyk_fixed_angle_same_pen_check.py`: generator.
- `samples/gcode/cmyk-fixed-angle-same-pen-check.gcode`: ready-to-run file.
- `software/tests/test_cmyk_fixed_angle_same_pen_check.py`: geometry tests.
- `software/README.md`: diagnostic index entry.
- `docs/project/ENGINEERING_LOG.md`: session record.
