---
id: WSW-20261202-001
date: 2026-12-02
category: windows-software
affected_categories:
  - windows-software
status: implemented
components:
  - software/qt_svg_to_gcode.pyw
  - software/converter_core/layer_set.py
  - software/converter_core/wave_rows.py
  - software/converter_core/gcode.py
tags:
  - cmyk
  - a-axis
  - trajectory
  - registration
  - multi-file
related:
  - ADR-016
  - ADR-013
---

# Shared A trajectory for four separate layer files

## Summary

The Convert page can now accept four external SVG layers in one action and
write four separate G-code files that share one page frame and one
coordinate-addressable A trajectory.

## Reason

Individually converting the Picture2Plotter layers allowed each ink to receive
a different bed plan. Cyan and Yellow stayed in benign ranges while Magenta
reached roughly `-2541..+1945` motor degrees and produced visible outliers.
A shared G54 origin alone did not prevent that because A was still planned per
file.

## Implementation

**File > Convert 4-Layer SVG Set...** and the Convert sidebar button accept
Cyan, Magenta, Yellow, and Black SVGs in order. The import requires identical
SVG page dimensions, derives one page center, and evaluates candidate paths
from every layer. The least-demanding non-stationary trajectory is sampled by
paper X in all output programs.

`converter_core/layer_set.py` owns the set-level planning and validates frame
identity, shared-A identity, reach, A rate, bed-step, and path tolerance.
`wave_rows.py` builds the shared schedule; `gcode.py` accepts it as a
program-level schedule and records `shared A trajectory` in the header. Four
files and a `shared-a-layer-set` JSON manifest are written.

## Verification

- `py -m unittest software.tests.test_layer_set software.tests.test_layer_set_ui -v`
  passes all shared-trajectory and main-tab tests.
- Full suite: 750 tests pass, one expected skip.
- Real `pen1`-`pen4` smoke run: one shared identity
  `shared-a-02d6cbe18e57`, maximum path radius `162.8 mm`, no over-tolerance
  moves, and `0.158 deg` peak bed trajectory.
- Documentation indexes rebuild and validate.

## Struggles and rejected approaches

Sharing only G54/page center was rejected because it does not constrain A.
Forcing every program to XY-only was rejected for this workflow because the
request requires an A trajectory. Letting each ink choose its own optimized
trajectory was rejected because it reproduces the Magenta outlier.

## Risks and follow-up

The shared trajectory guarantees identical commanded geometry, not identical
physical ink response. A four-color registration/grid coupon is still required
to verify bed following and pen offsets before a production print. Arbitrary
SVG sets without a common scanline structure should be treated as a diagnostic
failure rather than assumed suitable.

## Files

- `software/converter_core/layer_set.py`: set-level planning and validation.
- `software/converter_core/wave_rows.py`: shared trajectory construction.
- `software/converter_core/gcode.py`: schedule sampling and header identity.
- `software/converter_core/settings.py`: derived shared-schedule handoff.
- `software/converter_core/geometry.py`: physical SVG page-size parsing.
- `software/qt_svg_to_gcode.pyw`: four-file import, worker, save, and manifest.
- `software/tests/test_layer_set.py`: shared A and boundary regressions.
- `software/tests/test_layer_set_ui.py`: main-tab and four-file output tests.
- `software/README.md`: operator workflow and guarantees.
- `docs/decisions/ADR-016-shared-a-trajectory-layer-sets.md`: lasting design
  decision.
