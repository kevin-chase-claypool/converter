---
id: HW-20261229-009
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: implemented
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/cad/rotate_first_integrated_bed_inlay.py
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - integrated-bed
  - rotation
  - apriltag
  - index-magnet
  - 3mf
related:
  - HW-20261229-008
  - HW-20261229-001
---

# Rotate all first-release white bed markings CCW by 16.730839 degrees

## Summary

Created a separate owner-requested variant of the original dense face-down
integrated-bed 3MF:

`plotter-bed-apriltag-two-color-first-face-down-ccw16.730839.3mf`

Every white marking—the AprilTag cells/quiet zones, 15-inch circle and
portrait/landscape paper guides—is rotated **+16.730839° counter-clockwise in
the delivered face-down 3MF print view**. The bed and index-magnet geometry
stay fixed. Complementary black cavities are recut at the rotated positions.

The immutable first archive from `b208072e` remains unchanged and separate.

## Direction and magnet placement

The delivered print transform is `(x,y,z) -> (x,-y,top-z)`, which reverses Y.
A print-view CCW rotation therefore equals **−16.730839° clockwise in the
original face-up CAD coordinates** before the pre-flip transform. The
generator applies that equivalent face-up rotation, then flips the finished
pieces for printing.

Resulting AprilTag centers in delivered print view:

- first in ascending/normalized order: `B00 = +7.730839°`;
- last: `B01 = 349.730839°` (`−10.269161°`);
- wrap-around gap: `18°`, crossing the `0°` east/index reference;
- `B01`–`B00` gap contains the index-magnet reference at `0°`.

For completeness, `B19 = 25.730839°`; tags progress from B00 backward by18°
per ID around the print view because the physical print is pre-flipped.

## Implementation

- Reconstructs the original dense geometry from the exact linked Onshape BRep.
- Rotates all 60 white solids as one rigid pattern about bed-center Z by the
  equivalent original-face-up angle.
- Cuts the complementary black body from the fixed source bed after rotation.
- Restores the original dense tessellation settings
  (`0.02 mm / 0.10 rad`) and original pre-flip print transform.
- Writes a new filename and layout; does not modify the recovered original
  archive or later experimental `plotter-bed-apriltag-two-color.3mf`.
- Records expected tag centers and the B01/B00 index-magnet gap in layout JSON.

## Verification

- 3MF size: `4,289,655` bytes.
- SHA-256:
  `f2e358da7510a9947cde3b37ad199a17dabbf1d80bc37e81d5f18cd095407c74`.
- White mesh: 2,200 vertices, 4,304 triangles, closed manifold.
- Black mesh: 182,623 vertices, 365,242 triangles, closed manifold.
- Total facets: 369,546, matching the original dense release.
- Exact BRep closure: black + white − original bed = `−0.000002567 mm³`.
- White `Z=0.00-0.20 mm`; black body through `Z=15.27 mm`.
- Expected print-view endpoints `B01=349.730839°`, `B00=7.730839°`; wrap gap
  `18°` contains `0°`.
- `tools.tests.test_integrated_bed`: **11/11 passed** with Python 3.12.
- Documentation index generation and link checks passed.

No physical print has been performed.

## Risks and follow-up

- This preserves the original owner-selected dense mesh behavior and therefore
  does not incorporate later mesh/slicer-performance experiments.
- Physical print must confirm the rotated guide/tag positions relative to the
  actual index magnet and bed center.
- Do not overwrite this variant with later `plotter-bed-apriltag-two-color.3mf`
  experiments.

## Files

- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-first-face-down-ccw16.730839.3mf`.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-first-face-down-ccw16.730839-layout.json`.
- `tools/cad/rotate_first_integrated_bed_inlay.py`.
- `tools/tests/test_integrated_bed.py`.
- Integrated-bed README and engineering log.
