---
id: WSW-20261203-003
date: 2026-12-03
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/converter_core/bed_compensation.py
  - software/converter_core/cmyk.py
  - software/converter_core/gcode.py
  - software/converter_core/gcode_registration.py
  - software/converter_core/motion_check.py
  - software/converter_core/settings.py
  - software/converter_core/wave_rows.py
  - software/generator_tabs/cmyk_tab.py
  - software/tests/test_bed_compensation.py
  - software/tests/test_check_cmyk_wave_spacing.py
  - software/tests/test_cmyk_tab.py
  - software/tests/test_cmyk_wave_fidelity.py
  - software/tests/test_generator_tabs.py
  - software/tests/test_motion_check.py
  - software/tests/test_wave_rows_geometry.py
  - tools/check_cmyk_wave_spacing.py
  - tools/cmyk_wave_fidelity.py
  - software/README.md
tags:
  - cmyk
  - wave-screen
  - fixed-baselines
  - stationary-a
  - angular-spread
  - preview
  - white-paper
  - gcode
  - registration
related:
  - WSW-20261203-002
  - WSW-20261203-001
  - ADR-009
  - ADR-016
---

# Spread fixed Wave plates with stationary bed angles

## Summary

Fixed-baseline CMYK Wave now starts each ink at one prescribed bed angle and
then keeps A stationary:

| Ink | Bed angle |
|---|---:|
| Black | `0°` |
| Yellow | `22.5°` |
| Cyan | `45°` |
| Magenta | `67.5°` |

All four wave screens use one shared machine-frame X/Y lattice. During the
print, only the bed angle changes between files; every later travel and drawing
move is X/Y-only. The fast preview rotates each ink plate back for the paper
view, so the four colors visibly spread across different angular directions.

The new **White paper -> Leave white areas empty** option is enabled by
default. Source-white pixels produce no marks in any ink, including the
previously light-coverage sinusoidal rows.

## Reason

The prior fixed-baseline implementation put one 0-degree wave family in the
rotating bed frame and compensated X/Y back to the same paper coordinates. The
four files consequently stacked visually even though they used different A
metadata. The owner requested a visible angular shift between plates while
keeping each sinusoid simple enough to draw with stationary A.

Sinusoidal styles also historically retained the lightest raster coverage in
white areas. The owner asked for source white to remain bare paper, matching
Picture2Plotter's **Leave white areas empty** behavior.

## Implementation

- Fixed-baseline Wave forces **XY only** and uses the prescribed K/Y/C/M angle
  map. Save planning gives each ink its own fixed A offset.
- `parked_a_rotates_xy=False` keeps the base screen in the shared machine X/Y
  frame. The physical bed angle rotates each entire wave plate on paper.
  Registration crosses remain bed-frame geometry so software and physical
  registration can still be audited.
- G-code emits one fed startup `G1 A... F... (fixed bed angle)` command. It then
  omits A from all later travel and drawing commands. The motion parser carries
  the modal A position through those X/Y-only moves.
- Row-lock compensation is prepared separately at each ink's actual stationary
  bed angle. The no-XY-rotation path still evaluates the measured bed-frame
  correction at that angle.
- The CMYK preview creates separate paper-frame layer copies rotated by `-A`
  while leaving the saved layer files unrotated in the shared machine frame.
- Manifest version 7 now records `a_trajectory_mode:
  fixed_per_ink_bed_angles`, `xy_geometry_mode: shared_machine_frame`,
  `parked_a_rotates_xy: false`, and `fixed_bed_angles_deg`.
- Source luminance is computed before Auto levels. At luminance `>= 0.995`,
  every channel is zeroed and the paper mask is passed into Wave screening.
  The mask is applied after coverage smoothing so neighboring dark pixels
  cannot reintroduce sinusoidal marks into white paper.
- The Wave checker accepts the fixed-bed family, requires exactly one startup A
  command, verifies its motor angle from the prescribed map and theta ratio,
  proves startup A precedes X/Y motion, and rejects every later A word.
- The fidelity oracle uses the fixed per-ink angles for its G-code witness and
  rotates the rendered plates into the paper frame for the visual composite.

## Verification

- A real CmykTab save from
  `Golden Sunset Winter Family Selfie.png.theta-layout.json`, at reduced
  `1200 px` resolution for the software run, produced exactly one A command per
  file:
  - Black: `A0`
  - Yellow: `A270.7479`
  - Cyan: `A541.4958`
  - Magenta: `A812.2437`
- The saved manifest recorded the K/Y/C/M `0/22.5/45/67.5` degree map and
  `shared_machine_frame` X/Y mode.
- `tools\check_cmyk_wave_spacing.py` passed all four inks at `2.200000 mm`
  pitch with `0.000000 mm` baseline residual.
- `tools\check_gcode_motion.py --strict` passed all four files with zero
  drawing A rotation, zero A rate, and no rotating pen-up moves.
- The paper-frame fidelity composite at `512 px` visibly shows horizontal
  black, yellow/cyan/magenta families at increasing angles, and a blank white
  outer field.
- The saved-sidecar fidelity oracle remains overall `FAIL` on color,
  luminance/detail, and per-ink coverage thresholds after the intentional
  angular shift. Its fixed-angle Wave/G-code evidence passes; this change does
  not claim overall photographic color fidelity.
- Focused tests cover source-white masking before Auto levels, post-smoothing
  Wave suppression, modal A retention, prescribed angles, single-A emission,
  preview rotation, and bed-angle-specific row-lock compensation.
- Complete converter discovery passes `766` tests in `267.923 s` with one
  expected OpenGL-context skip. Python compilation passes for every changed
  module and both helper tools.

## Struggles and rejected approaches

- Repeating the same A word on every X/Y move made A logically stationary but
  did not satisfy the requested one-rotation-then-X/Y-only program.
- Rotating the X/Y geometry back into the parked bed frame preserved ordinary
  paper registration but canceled the requested angular spread.
- Rotating only the preview without changing G-code generated a misleading
  picture that the machine would not reproduce.
- Zeroing source-white channels only before Wave smoothing left light
  sinusoidal coverage that could bleed in from a neighboring dark region.

## Risks and follow-up

- This is an artistic spread mode: each whole wave plate, including its tone
  mask, rotates on paper. Registration crosses stay bed-locked, but color-image
  overprint is not expected to remain pointwise registered.
- A physical four-pass sheet is required to judge angular spread, cross-angle
  crossings, registration-cross alignment, overprint, and bare-paper quality.
- The white gate models source pixels, not felt-tip bleed or paper absorption.
- The four plate rotations intentionally change per-color image placement, so
  the existing whole-image color/detail oracle remains a separate unresolved
  quality gate.
- Long existing recipes default to **Leave white areas empty** when the saved
  sidecar predates this field.

## Files

- `software/converter_core/cmyk.py`: fixed screen/bed angle maps and source
  paper mask.
- `software/converter_core/wave_rows.py`: post-smoothing white coverage gate.
- `software/converter_core/settings.py`: parked-A screen-only geometry flag.
- `software/converter_core/bed_compensation.py`: no-XY-rotation compensation
  path evaluated at the actual bed angle.
- `software/converter_core/gcode.py`: one-startup-A emission, X/Y-only moves,
  registration-mark exception, and modal fixed-A planning support.
- `software/converter_core/motion_check.py` and
  `software/converter_core/gcode_registration.py`: modal A retention for
  omitted-axis moves.
- `software/generator_tabs/cmyk_tab.py`: per-ink plans, paper preview rotation,
  white control, recipe persistence, fixed-bed manifests, and preflight.
- `software/tests/*` and `tools/*`: fixed-angle/checker/fidelity regressions.
- `software/README.md`, ADR-009, ADR-016, `docs/integration/INTERFACES.md`,
  `docs/testing/TEST_PLAN.md`, `docs/project/ROADMAP.md`, and
  `docs/project/ENGINEERING_LOG.md`: current contract, verification gates, and
  remaining physical risk.
