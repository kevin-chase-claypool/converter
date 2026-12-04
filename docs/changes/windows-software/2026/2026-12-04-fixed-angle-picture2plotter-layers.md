---
id: WSW-20261204-003
date: 2026-12-04
category: windows-software
affected_categories:
  - windows-software
components:
  - software/converter_core/layer_set.py
  - software/qt_svg_to_gcode.pyw
  - software/tests/test_layer_set.py
  - software/tests/test_layer_set_ui.py
  - samples/gcode/picture2plotter/
  - software/README.md
  - docs/integration/INTERFACES.md
  - docs/decisions/ADR-016-shared-a-trajectory-layer-sets.md
  - docs/testing/TEST_PLAN.md
  - docs/project/ENGINEERING_LOG.md
tags:
  - picture2plotter
  - sinusoids
  - four-layer-svg
  - stationary-image
  - fixed-bed-angles
  - cmyk
  - sample-output
status: implemented
related:
  - WSW-20261202-002
  - WSW-20261202-003
  - WSW-20261203-004
  - ADR-016
---

# Use fixed per-colour angles for Picture2Plotter layers

## Summary

The **Convert 4-Layer SVG Set...** workflow now keeps a Picture2Plotter image
stationary while changing each ink's sinusoidal direction:

| Ink | Fixed bed angle |
|---|---:|
| Black | `0°` |
| Yellow | `22.5°` |
| Cyan | `45°` |
| Magenta | `67.5°` |

Each output file has one startup A command and no drawing A motion afterward.

## Reason

Picture2Plotter already produces the desired four sinusoidal CMYK SVG layers.
Reimplementing its image pattern inside the converter would duplicate a working
external workflow and produce a different drawing. The only required change is
the layer orientation: rotate each completed paper layer by an additional
`22.5°` from Black without moving the picture.

The previous four-layer SVG action shared one nonzero rotating-bed trajectory.
That preserved the file frame but did not apply the requested fixed angular
spread.

## Implementation

- Add `plan_fixed_angle_layer_set` in `layer_set.py`, accepting one fixed bed
  angle per colour.
- Keep every input contour in the shared paper frame. Planning pre-rotates the
  machine X/Y frame against the parked A angle, so bed rotation restores the
  original image orientation while the sinusoid direction changes.
- Use fixed theta mode, one `fixed-bed-angle-<ink>-<angle>` identity per file,
  and no later A words.
- Change the four-layer SVG action to emit
  `kind: fixed-angle-layer-set`, version 2, with the angle map and per-layer A
  identities.
- Regenerate the `samples/gcode/picture2plotter/` set from the owner's four
  replacement Picture2Plotter SVGs.

## Verification

- Unit coverage proves the emitted K/Y/C/M motor angles, one startup A value
  per file, four distinct fixed-angle identities, and a common paper-space
  image centroid after inverse bed rotation.
- Main-window worker coverage proves the manifest records
  `K 0 / Y 22.5 / C 45 / M 67.5`.
- All four regenerated sample files pass
  `tools\check_gcode_motion.py --strict`: zero bed rotation during drawing,
  zero A rate during drawing, no pen-up rotation, and zero measured bed-path
  bow.
- The regenerated sample manifest records `178.758 mm` planning radius,
  `179.205/179.173/179.108/179.272 mm` maximum ink radii, and
  `526/89073/116395/81616` drawing moves for C/M/Y/K.
- Focused layer-set tests pass `8 / 8`. Complete converter discovery passes
  `781` tests in `325.034 s` with one expected OpenGL-context skip.

## Struggles and rejected approaches

- Rebuilding Picture2Plotter's wave-strokes algorithm in the converter was
  rejected: it changed the artist's pattern and duplicated an external tool.
- Keeping one shared rotating A trajectory was rejected because it cannot make
  four stationary sinusoidal directions.
- Hand-editing the sample G-code was rejected; the files were regenerated
  through the same production parser, planner, compensation, and motion guard
  used by the app.

## Risks and follow-up

- This is software-coordinate evidence. A physical four-pass print after one
  HOME + REGISTER is still required to confirm pen alignment, bed following,
  ink overprint, and paper registration.
- The bed must remain at each file's startup angle for its entire drawing. A
  reset, manual A jog, or re-registration between files invalidates the
  stationary-image relationship.

## Files

- `software/converter_core/layer_set.py`: fixed-angle multi-layer planning.
- `software/qt_svg_to_gcode.pyw`: worker, manifest, labels, and save status.
- `software/tests/test_layer_set.py` and
  `software/tests/test_layer_set_ui.py`: angle and stationary-frame checks.
- `samples/gcode/picture2plotter/`: regenerated four-layer sample set and
  manifest.
- `software/README.md`, `docs/integration/INTERFACES.md`, ADR-016, and the test
  plan: current workflow, lasting decision, and verification procedure.
- `docs/project/ENGINEERING_LOG.md`: session evidence.
