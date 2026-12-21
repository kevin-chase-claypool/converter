---
id: WSW-20261221-016
date: 2026-12-21
category: windows-software
affected_categories:
  - windows-software
  - rp23cnc-software
status: verified
components:
  - software/converter_core/gcode.py
  - v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs
  - v2/src/ConverterV2.NativePlanning/CmykFixedAngleGCodeGenerator.cs
tags:
  - converter
  - gcode
  - full-retract
  - lifthome
  - gp2
  - m65
  - p115
  - parking
related:
  - RPSW-20261221-010
  - docs/report/lab-notes/2026-12-21-wireless-square-first-attempt-timeout.md
---

# Hold Aux0 for the full 3-second retract before release

## Summary

Every converter program now emits `G4 P3.0` immediately after `M65 P0` and
before the optional `G65 P115 Q0 A3 W1` and `M64 P0`. This gives the toolhead
its required full-retract window before the Aux0/GP28 arm is released.

## Reason

The first wireless 2-inch square printed accurately and the pen lifted to
normal M5 `PEN_CLEAR`, but the operator observed that it did not continue to
the GP2 `LIFT_HOME` switch at program end. GP27 was already asserted from M5,
so `P115 Q0` could accept that existing clear-ready level immediately. The
following `M64 P0` released Aux0 before the toolhead's three-second
`BOOT_LIFT_TIME_MS` retract completed.

## Implementation

- Python `append_full_retract` always emits `M65 P0`, `G4 P3.0`, then the
  optional P115 Q0 warn-only acknowledgement, then `M64 P0`.
- Applied the same dwell to C# native outline and fixed-angle CMYK writers.
- Applied the same dwell to rotation calibration and all diagnostic generator
  tools that emit the manual production epilogue.
- Regenerated the affected committed sample programs and the intentional
  Python parity baseline.

## Verification

- Focused Python suites:
  - `test_theta_feed.py`: 26/26 passed.
  - `test_cmyk_fixed_angle_same_pen_check.py`: 7/7 passed.
  - `test_bed_compensation.py`: 48/48 passed.
  - `test_pen_clear_test.py`: 3/3 passed.
- .NET Debug and Release suites: **484/484** each; Release build 0
  warnings/errors.
- Full legacy Python discovery ran 853 tests: three changed G-code snapshot
  failures were corrected by regenerating their committed samples and now
  pass in the focused suites. Seven unrelated CMYK/Wave geometry assertions
  remain in `test_cmyk_tab.py` and `test_wave_rows_geometry.py`; those paths
  were not changed by this fix.
- Regenerated square plan now has 34 lines and ends
  `M65 P0`, `G4 P3.0`, `G65 P115 Q0 A3 W1`, `M64 P0`, G53 park, `M2`.
- Uploaded and validated the corrected plan as job
  `038d3fd03cb5-f9df97d3` (SHA-256
  `038d3fd03cb539c0c241d6ec7ffa7501c8fe0052d98ddc12df248a818b78bf6d`);
  the supervised retry completed automatically in 45.6 s.
- Operator visual confirmation after the corrected run: the square looked
  perfect, the pen moved all the way up to the GP2 lift-home limit switch,
  and then parked normally.

## Struggles and rejected approaches

Relying on P115 Q0 as the retract timer was rejected because Q0 accepts an
already-clear GP27 level and cannot distinguish normal M5 clearance from
reaching GP2. Adding only a longer W1 fallback dwell was rejected because the
success path could still release Aux0 immediately.

## Risks and follow-up

- Live confirmation passed on the corrected wireless square.
- Existing previously generated G-code retains the old epilogue until
  regenerated.
- The seven unrelated legacy Python geometry failures remain open baseline
  work.

## Files

- `software/converter_core/gcode.py` and `rotation_calibration.py`: Python
  emitters.
- `v2/src/ConverterV2.NativePlanning/NativeGCodeWriter.cs` and
  `CmykFixedAngleGCodeGenerator.cs`: C# emitters.
- `tools/make_*.py`: diagnostic epilogues.
- `software/tests/test_theta_feed.py` and
  `test_cmyk_fixed_angle_same_pen_check.py`: expected lifecycle coverage.
- Regenerated sample G-code files and
  `v2/tests/ConverterV2.Tests/Fixtures/python-parity-baseline.json`.
- `software/README.md`, lab note, roadmap, and engineering log.
