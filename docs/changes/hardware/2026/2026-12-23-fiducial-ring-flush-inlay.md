---
id: HW-20261223-004
date: 2026-12-23
category: hardware
affected_categories:
  - hardware
status: implemented
components:
  - camera-inspection/fiducial-ring
  - tools/cad/generate_fiducial_ring.py
  - tools/tests/test_fiducial_ring.py
tags:
  - camera-inspection
  - fiducial-ring
  - 3mf
  - first-layer-inlay
  - embedded-color
  - manual-filament-swap
related:
  - HW-20261223-003
  - HW-20261223-002
---

# Replace overhanging swap variant with flush first-layer fiducial inlay

## Summary

Corrected the first-layer color approach. The previous pre-flipped single-mesh
3MF put only disconnected white islands on layer 1 and started a full black
annulus one layer higher, producing unsupported recess/overhang surfaces. It
was removed.

The replacement
`camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in-first-layer-inlay.3mf`
is a pre-flipped two-material grouped object with white fiducials embedded
flush in a black body on the same first layer.

## Reason

The owner clarified the requirement: two colors must print on the same layer,
with white embedded in black, not a color change at a Z layer boundary.
Putting a full black annulus above white-only layer-1 islands was invalid and
required support.

## Implementation

- White fiducial geometry occupies `Z=0.00-0.20 mm` only.
- The black body occupies the complementary gap-filling area of the annulus
  on `Z=0.00-0.20 mm`, then is a continuous full annulus from
  `Z=0.20-1.40 mm`.
- White and black bottom faces are co-planar at `Z=0`. Layer 2 is supported
  across its entire area by the combined black/white layer below.
- The 3MF contains one grouped object with two colored parts/materials:
  `white_fiducial_inlay` and `black_body_with_flush_cavities`.
- CadQuery verifies white volume plus black volume equals the complete 1.40 mm
  ring volume, preventing overlap, gaps or cavity overhang.
- The ring is printed face-down and turned over after printing so the flush
  white-in-black face points outward.
- For one extruder and no AMS, toolpaths must place all white layer-1 paths
  first, pause/change to black while still inside layer 1, then print the
  complementary black layer-1 paths and all upper layers.

## Verification

- `tools.tests.test_fiducial_ring`: **3/3 passed** with Python 3.12.
- OrcaSlicer `--info` loaded the new inlay: exit 0,
  `457.199280 x 457.199646 x 1.400000 mm`, `number_of_facets = 16472`,
  `manifold = yes`, `number_of_parts = 59`, volume `48225.640625 mm^3`.
- The 59 parts are one continuous black body plus 58 white inlay volumes,
  grouped under one colored object as expected for an inlay with disconnected
  tag cells.
- The obsolete first-layer-swap 3MF was removed and `HW-20261223-003` marked
  superseded.

No physical print was performed.

## Struggles and rejected approaches

- The rejected `HW-20261223-003` geometry had white islands at `Z=0-0.20 mm`
  and full black ring at `Z=0-1.40 mm`. Orca reported it manifold only because
  it checked the full-volume union; it still represented unsupported first
  layer recesses when sliced face-down.
- A single-material mesh cannot encode two colors on the same layer. The
  replacement therefore uses two named material volumes. With no AMS, the
  manual pause must occur inside layer 1 after all white extrusions.
- The normal black-then-white final-layer relief 3MF remains as a simpler
  geometry, but it is not flush embedded color.

## Risks and follow-up

- Generic 3MF stores geometry and colors, not a guaranteed mid-layer pause.
  The operator must verify Orca's sliced layer-1 ordering and insert exactly
  one manual filament change at the white/black boundary. If black paths are
  emitted before all white paths, the single-spool inlay is not printable as
  intended.
- Physical first-layer adhesion, over-extrusion across color boundaries,
  flushness, contrast and tag decode remain first-article checks.
- A multi-material/IDEX printer would avoid manual mid-layer swap complexity;
  the current owner setup has no AMS and will use the manual sequence.

## Files

- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in-first-layer-inlay.3mf`
- `camera-inspection/fiducial-ring/fiducial-ring-layout.json`
- `camera-inspection/fiducial-ring/README.md`
- `tools/cad/generate_fiducial_ring.py`
- `tools/tests/test_fiducial_ring.py`
- `docs/changes/hardware/2026/2026-12-23-fiducial-ring-first-layer-swap.md`
- `docs/report/lab-notes/2026-12-23-fiducial-ring-outer-1in-prototype.md`
- `docs/project/ENGINEERING_LOG.md`
- `camera-inspection/hardware-inventory.md`, `calibration.md`, `README.md`,
  `roadmap.md`, `docs/hardware/MECHANICAL_FRAME.md`, `docs/hardware/cad/README.md`
