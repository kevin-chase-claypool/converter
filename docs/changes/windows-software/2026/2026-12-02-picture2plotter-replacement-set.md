---
id: WSW-20261202-003
date: 2026-12-02
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - samples/gcode/picture2plotter/
tags:
  - shared-a
  - picture2plotter
  - replacement-output
  - sample-output
related:
  - WSW-20261202-001
  - WSW-20261202-002
  - ADR-016
---

# Replace the Picture2Plotter shared-A sample set

## Summary

Regenerated the four-layer Picture2Plotter G-code set from the owner's newer
SVG downloads and overwrote the five existing files in
`samples/gcode/picture2plotter/`.

## Reason

The owner supplied replacement `pen1 (1)` through `pen4 (1)` layers and wants
the shared-A output folder to contain those newer drawings instead of the
previous set.

## Implementation

The main Convert page accepted the replacement files in Cyan, Magenta, Yellow,
Black order. The existing Manual `0.95` scale, `2800 mm/min` feed, Xθ/Yθ
motion, tolerance, pen settings, and active `f85ec410dbac` compensation profile
were retained.

The new shared schedule is `shared-a-c89aba93371f`. The output base remains
`Golden Sunset Winter Family Selfie`, so the four color programs and the set
manifest replaced the prior versions without duplicate filenames.

## Verification

- Manifest kind is `shared-a-layer-set`; all four recorded sources are the new
  `(1)` SVG files.
- Every G-code header has `shared-a-c89aba93371f`, frame center
  `199.500,282.150`, and Xθ/Yθ motion.
- Every layer emits the same A range, `0.0000..0.8547` motor degrees. No layer
  is an A-axis outlier.
- All four `py tools/check_gcode_motion.py <file> --strict` runs pass.
- Worst bed-path bows are Cyan `0.111 mm`, Magenta `0.003 mm`, Yellow
  `0.001 mm`, and Black `0.013 mm`; no bare `G0` rotation occurs.
- Documentation indexes rebuild and validate.

## Struggles and rejected approaches

None. The replacement used the corrected page-frame shared-A implementation
from `WSW-20261202-002`.

## Risks and follow-up

This is software-coordinate verification only. A fresh four-color physical
coupon after one HOME + REGISTER remains the final acceptance test for pen
alignment, bed following, ink spread, and paper registration.

## Files

- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Cyan.gcode`:
  replacement Cyan program.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Magenta.gcode`:
  replacement Magenta program.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Yellow.gcode`:
  replacement Yellow program.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-Black.gcode`:
  replacement Black program.
- `samples/gcode/picture2plotter/Golden Sunset Winter Family Selfie-set.json`:
  replacement shared trajectory manifest.
