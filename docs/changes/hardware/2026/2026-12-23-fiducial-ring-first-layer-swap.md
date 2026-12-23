---
id: HW-20261223-003
date: 2026-12-23
category: hardware
affected_categories:
  - hardware
tags:
  - camera-inspection
  - fiducial-ring
  - 3mf
  - orcaslicer
  - manual-filament-swap
  - first-layer
status: superseded
components:
  - camera-inspection/fiducial-ring
  - tools/cad/generate_fiducial_ring.py
  - tools/tests/test_fiducial_ring.py
related:
  - HW-20261223-002
  - HW-20261223-004
---

# Add pre-flipped first-layer-swap fiducial-ring 3MF

> **Superseded by `HW-20261223-004`:** This first attempt placed only white
> islands on layer 1 and started the full black annulus above, creating an
> unsupported recess/overhang surface. Its 3MF was removed. The replacement is
> a co-planar two-material first-layer inlay with complementary black support
> on the same layer.

## Summary

Added
`camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in-first-layer-swap.3mf`
for the owner-selected single-extruder process. It is pre-flipped so layer 1
at `Z=0.00-0.20 mm` contains only the white fiducial geometry. The operator
loads white, prints layer 1, manually swaps to black with no AMS/MMU, prints
the six-layer annular body through `Z=1.40 mm`, then turns the finished ring
over so the tag face points outward.

## Reason

The owner requested that the sole color change occur on/after layer 1. The
existing normal-orientation 3MF swaps only for the final white relief layer.
Because no AMS is available, the new process must use one physical filament
slot and a manual pause rather than multi-material extrusion.

## Implementation

- The generator now writes the same Boolean-unioned print mesh in two
  orientations: the existing normal top-relief 3MF and a new mesh rotated
  180 degrees about X and translated to start at Z=0.
- The pre-flipped mesh has white-only geometry from `Z=0-0.20 mm` and full
  black annular geometry from `Z=0.20-1.40 mm`. No second extruder or
  co-planar two-material layer is required.
- The new 3MF is a single manifold mesh with one material slot named for the
  manual white-to-black process. Its embedded readme gives the layer-1 swap
  and post-print turnover.
- `fiducial-ring-layout.json` now enumerates both print variants, filament
  order, layer height, swap layer/Z and post-print orientation.

## Verification

- `tools.tests.test_fiducial_ring`: **3/3 passed** with Python 3.12, including
  both 3MF variants and all artifact hashes.
- Installed OrcaSlicer CLI loaded the new file with `--info`: exit 0,
  `457.199280 x 457.199646 x 1.400000 mm`, `number_of_facets = 13320`,
  `manifold = yes`, `number_of_parts = 1`, volume `41831.445312 mm^3`.
- The colored STEP and normal black-body-first/white-last 3MF remain
  unchanged.

No physical print was performed.

## Struggles and rejected approaches

- A layer-boundary swap in one extruder cannot create a flush co-planar
  two-color surface: all material before the swap is white and all material
  after it is black. This variant therefore remains a 0.20 mm relief pattern,
  printed face-down.
- A brim around every disconnected white island would print white material
  into black cells and alter the tag. The instructions leave brim off and
  call out the need to verify first-layer adhesion.

## Risks and follow-up

- The disconnected white quiet-zone frames and data cells print directly on
  the build plate. A failed small island will corrupt its tag.
- The remaining black annulus prints above those islands. This is a valid
  one-swap relief process but is less forgiving than putting the continuous
  black base on the bed first.
- Physical first-layer retention, final contrast, printed pitch/dimensions,
  flatness and mounted-camera decode remain open.
- This is not a flush embedded-color process. True flush color requires
  multi-material capability or a custom pause/order during layer 1.

## Files

- `camera-inspection/fiducial-ring/fiducial-ring-18in-outer-1in-first-layer-swap.3mf`
- `camera-inspection/fiducial-ring/fiducial-ring-layout.json`
- `camera-inspection/fiducial-ring/README.md`
- `tools/cad/generate_fiducial_ring.py`
- `tools/tests/test_fiducial_ring.py`
- `docs/report/lab-notes/2026-12-23-fiducial-ring-outer-1in-prototype.md`
- `docs/project/ENGINEERING_LOG.md`
- `camera-inspection/hardware-inventory.md`, `calibration.md`, `README.md`,
  `roadmap.md`
