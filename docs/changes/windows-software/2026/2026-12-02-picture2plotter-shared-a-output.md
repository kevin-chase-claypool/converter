---
id: WSW-20261202-002
date: 2026-12-02
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/layer_set.py
  - software/converter_core/wave_rows.py
  - software/converter_core/motion_check.py
  - software/tests/test_layer_set.py
  - software/tests/test_motion_check.py
  - software/README.md
  - samples/gcode/picture2plotter/
tags:
  - shared-a
  - picture2plotter
  - regression
  - path-tolerance
  - sample-output
related:
  - WSW-20261202-001
  - ADR-016
---

# Correct and publish the Picture2Plotter shared-A set

## Summary

Generated and software-verified the five-file Picture2Plotter output set in
`samples/gcode/picture2plotter/`. Fixed the page-frame mismatch that initially
made every emitted drawing move hold at `A0`, and corrected the saved-program
motion audit to measure bow after decoding machine points back into the bed
frame.

## Reason

The first current-app run produced a valid-looking manifest and common
`shared-a` header, but every G-code drawing move carried `A0`. The page was
420 x 594 mm. Its 0.95-scaled frame center was `(199.5, 282.15)`, while the
schedule was built around `(0, 0)` and then sampled with contours that
`plan_program` had already recentered. The resulting X positions had no
overlap in the relevant schedule region, so the command was effectively
parked-bed despite selecting Xθ/Yθ.

A second defect appeared when the schedule was applied: the saved-program
checker passed already-rotated G-code X/Y coordinates to a bed-frame bow
calculation. This caused valid shared-A output to fail the normal path
tolerance guard.

## Implementation

`layer_set.py` now supplies the configured shared page frame to the schedule
builder. `wave_rows.py` centers every candidate in that page frame before
planning the trajectory and then uses the normal bed origin for planner
kinematics. `motion_check.py` converts each emitted machine point back through
its commanded bed angle before evaluating the bed-frame path chord.

The requested run used the main **Convert** page, Manual fit, scale `0.95`,
feed `2800 mm/min`, and Xθ/Yθ. The active `f85ec410dbac` bed-compensation
profile and all unspecified settings were retained. The four source files were
selected in Cyan, Magenta, Yellow, Black order.

## Verification

- The emitted set contains exactly the requested four G-code files and
  `Golden Sunset Winter Family Selfie-set.json`.
- Manifest kind is `shared-a-layer-set`; identity is
  `shared-a-4ddcba5cf66b`; page-frame center is `(199.5, 282.15)`.
- Every G-code header contains the same `shared-a-4ddcba5cf66b` schedule,
  `199.500,282.150` frame center, and `x_theta/y_theta` motion mode.
- Emitted A ranges are Cyan `-2.7304..0`, Magenta `-2.7349..0`, Yellow
  `-2.7353..0`, and Black `-2.7353..0` motor degrees. No layer is an outlier;
  the largest per-layer `|A|` spread is `0.0049` motor degrees.
- All four `py tools/check_gcode_motion.py <file> --strict` runs pass. Worst
  bed-path bows are Cyan `0.084 mm`, Magenta `0.002 mm`, Yellow `0.002 mm`,
  and Black `0.001 mm`; no bare `G0` rotation occurs.
- `py -m unittest discover -s software\tests -p "test_*.py" -v` passes
  `752` tests with one expected OpenGL-context skip.
- Documentation indexes rebuild and validate.

## Struggles and rejected approaches

The original write was rejected as an output milestone because a common
manifest identity does not prove that nonzero A motion reached the files.
Changing only the schedule frame exposed the checker's coordinate-space error
and caused a valid `0.05 mm` UI regression to fail. Both sides were fixed and
covered before rerunning the GUI.

## Risks and follow-up

This is software-coordinate evidence only. A fresh four-color physical coupon
after one HOME + REGISTER remains the final acceptance test for pen offsets,
bed following, ink spread, and overlay. The active compensation profile's
outer extrapolated annulus also remains physically unverified.

## Files

- `software/converter_core/layer_set.py`: build the shared schedule in the
  configured page frame.
- `software/converter_core/wave_rows.py`: center candidate trajectories before
  planning their bed angles.
- `software/converter_core/motion_check.py`: decode machine points into the bed
  frame before path-bow analysis.
- `software/tests/test_layer_set.py`: regress page-offset shared-A motion.
- `software/tests/test_motion_check.py`: regress rotated-machine-point bow
  measurement.
- `software/README.md`: document the coordinate-frame requirement.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Cyan.gcode`:
  verified Cyan output.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Magenta.gcode`:
  verified Magenta output.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Yellow.gcode`:
  verified Yellow output.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Black.gcode`:
  verified Black output.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-set.json`:
  shared trajectory and per-program bounds.
