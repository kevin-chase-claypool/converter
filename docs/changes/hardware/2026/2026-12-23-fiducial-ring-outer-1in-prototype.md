---
id: HW-20261223-002
date: 2026-12-23
category: hardware
affected_categories:
  - hardware
  - windows-software
status: implemented
components:
  - camera-inspection/fiducial-ring
  - tools/cad/generate_fiducial_ring.py
  - tools/tests/test_fiducial_ring.py
tags:
  - camera-inspection
  - fiducial-ring
  - april-tag
  - tag36h11
  - step
  - 3mf
  - orcaslicer
  - cadquery
  - color-swap
related:
  - ADR-012
  - HW-20261223-001
---

# Generate outer-1-inch fiducial-ring STEP and 3MF prototype

## Summary

Generated the first printable camera fiducial-ring prototype at the owner's
direction. It uses the outer 1-inch radial band of the 18-inch rotating bed and
is staged for one black-to-white filament swap. The release contains a colored
STEP assembly, a single-manifold-mesh OrcaSlicer 3MF, exact layout JSON, a
top-view preview and a reproducible CadQuery/OpenCV generator.

This supersedes the earlier same-day manufacturing hold for prototype release.
It does not claim that tag decoding, contrast, dimensions or fastening have
been physically qualified.

## Reason

The OV5647 now returns still images, and the post-print analysis foundation
needs permanent optical bed-center/Theta-zero references. The prior design
note correctly withheld provisional geometry until the owner selected the
allowed bed band and color process. The owner directed the outer 1 inch,
black background and white fiducials with one color swap.

The 18-inch OD / 16-inch ID ring keeps its inner edge at 203.2 mm radius,
12.7 mm beyond the owner-confirmed 15-inch stock edge. That avoids the larger
installed stock/drawing envelope and gives the tag footprint clearance from
the declared ring boundaries.

## Implementation

- `tools/cad/generate_fiducial_ring.py` uses OpenCV's
  `DICT_APRILTAG_36h11` encoder for 20 unique IDs, not hand-designed codes.
- Each coded marker is 8 modules square at 1.5 mm/module = 12.0 mm, surrounded
  by a one-module (1.5 mm) white quiet zone. Total tag footprint is 15 mm
  square.
- The tags sit at 215.9 mm center radius, every 18 degrees. `B00` is east/+X
  and points outward; IDs increase counter-clockwise.
- The black background annulus spans `Z=0-1.20 mm`. White quiet-zone and white
  data-cell relief spans `Z=1.20-1.40 mm`; black marker cells remain on the
  recessed black base. This allows one swap to white before the last 0.20 mm
  layer at a recommended 0.20 mm layer height.
- CadQuery exports a colored STEP assembly with named
  `black_background` / `white_fiducial_relief` objects.
- The 3MF is deliberately one union print mesh rather than two colored
  components. The one-filament swap happens globally by Z; a single manifold
  mesh avoids forcing a second extruder or producing coincident two-body
  interfaces in OrcaSlicer.
- The layout JSON preserves all 20 10-by-10 white/black module masks, tag
  transforms and SHA-256 hashes for the generated artifacts.
- A 0.001 mm computational overlap makes white-cell Boolean unions valid in
  OpenCascade. It does not alter the intended print-scale module boundaries.

## Verification

- `tools.tests.test_fiducial_ring` passed **3/3** with Python 3.12:
  OpenCV decoded all 20 IDs from the full generated preview; all white solids
  are valid; conservative white geometry lies inside the ring with about
  5.199 mm inner and 5.073 mm outer clearance; volumes, colors, XML/ZIP
  integrity and artifact hashes match.
- CadQuery 2.6.1 generated the colored STEP and valid manifold print union.
- Trimesh loads the 3MF as one watertight component with consistent winding.
- Installed OrcaSlicer CLI loaded the 3MF with `--info`: exit 0,
  `457.199280 x 457.199646 x 1.400000 mm`, `number_of_facets = 13320`,
  `manifold = yes`, `number_of_parts = 1`, volume `41831.503906 mm^3`.
- The generated files and hashes are recorded in the machine-readable layout
  and in
  `docs/report/lab-notes/2026-12-23-fiducial-ring-outer-1in-prototype.md`.

Physical print, camera decode and dimensional checks were not performed.

## Struggles and rejected approaches

- An initial transform mapped tag-right and tag-up through a reflection; the
  generated preview would not decode. Replacing it with the proper
  `angle - 90 deg` local rotation decoded all IDs.
- A shaded STEP-style assembly in the 3MF produced two touching volumes.
  OrcaSlicer loaded it but reported multiple parts/open edges. The print 3MF
  was changed to one Boolean-fused union mesh, which Orca reports as one
  manifold part.
- Exact cell unions exposed non-manifold point contacts in three patterns.
  A one-micron overlap produces valid manifold unions without meaningful
  module growth.
- The model was not constrained by the earlier provisional 218 mm tag radius.
  The released prototype centers the complete quiet-zone footprint at
  215.9 mm, the middle of the owner-selected 25.4 mm radial band.

## Risks and follow-up

- The real mounted OV5647 pixel scale/focus/FOV and lighting are still
  unmeasured. The 12 mm coded square is a prototype choice; physical decode
  may require a different module size, family or relief depth.
- White cells are raised one 0.20 mm layer while black cells remain recessed;
  physical contrast and top-layer adhesion must be checked.
- This geometry has no holes, lip, clip or locating feature. A repeatable
  attachment must be designed after measuring the actual bed rim.
- Material shrinkage, warp and flat seating affect the 457.2 mm outside fit.
- Nominal tag angles are not angular ground truth. Commission actual poses
  relative to the optically estimated center and `B00` zero.
- Production promotion remains blocked until first-article decode/dimensions,
  lighting stability and fastening repeatability pass.

## Files

- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.step`
- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in.3mf`
- `camera-inspection/fiducial-ring/fiducial-ring-layout.json`
- `camera-inspection/fiducial-ring/fiducial-ring-preview.png`
- `camera-inspection/fiducial-ring/README.md`
- `tools/cad/generate_fiducial_ring.py`
- `tools/tests/test_fiducial_ring.py`
- `docs/hardware/cad/README.md`
- `docs/hardware/MECHANICAL_FRAME.md`
- `camera-inspection/README.md`, `calibration.md`, `hardware-inventory.md`,
  `roadmap.md`
- `docs/report/lab-notes/2026-12-23-fiducial-ring-outer-1in-prototype.md`
- `docs/report/lab-notes/README.md`
- `docs/project/ENGINEERING_LOG.md`
