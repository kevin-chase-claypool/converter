---
id: HW-20261229-003
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: superseded
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/cad/generate_integrated_bed.py
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - integrated-bed
  - orcaslicer
  - tessellation
  - circular-guide
  - 3mf
  - verification
related:
  - HW-20261229-002
---

# Restore the smooth circular paper guide without reintroducing the Orca stall

> **Superseded by `HW-20261229-006` for the complete bed mesh:** The smooth
> 126-vertex white paper guide remains correct. However, the lightweight black
> body still used a 16-segment outer bed rim with 4.44 mm chord sag. The
> replacement keeps this white mesh and adds exact smooth rim-band overlays
> inside the black bed volume.

## Summary

The owner inspected the sliced preview and correctly identified that the
printed bed face was not circular. The preceding all-coarse mesh had stabilized
Orca wall generation but approximated each boundary of the 15-inch paper guide
as a **16-sided polygon**.

The released artifact now uses separate tessellation for the two closed
material meshes:

- white fiducials and guides: `0.02 mm` linear / `0.10 rad` angular;
- structured black bed body: `0.05 mm` linear / `0.80 rad` angular.

Both circular boundaries of the white 1.5 mm guide now contain 126 vertices,
with a maximum angular step of 2.857° and chord sag below 0.060 mm. The model
still loads as a manifold, retains both full XY envelope extents and completes
the owner-preset two-color headless slice in 40.5 seconds.

## Reason

The owner supplied a close-up of the sliced white guide and reported that the
bed was not circular. Inspection of the actual committed 3MF confirmed it:

- inner guide radius `189.75 mm`: 16 vertices, uniform 22.5° gaps;
- outer guide radius `191.25 mm`: 16 vertices, uniform 22.5° gaps.

The analytic CadQuery guide was circular and the synthetic face preview drew
that analytic shape. The defect existed in the global coarse print
tessellation introduced by `HW-20261229-002`. Load-time manifold status and
headless slice completion did not detect visual/geometric faceting.

## Rejected fixes

- Keeping the all-coarse mesh was rejected because the visible 16-gon does not
  represent the approved circular paper guide.
- Per-face selective OCC remeshing produced smooth circles but mixed edge
  discretizations. The assembled mesh had 3,022 boundary-edge mismatches and
  failed the closed-manifold check.
- Tessellating the entire closed mesh finely and applying VTK topology-
  preserving quadric decimation to the black body produced a closed manifold
  with 80,352 triangles and smooth boundaries. Orca exceeded a 90-second
  two-color slice test because the irregular decimated topology still made
  wall generation pathologically slow. It was rejected.
- Global finer angular settings were already shown by `HW-20261229-002` to
  exceed the practical slicing window on the 720-tooth body.

## Implementation

- White inlay and guide mesh uses its own fine OCC tessellation:
  `0.02 mm / 0.10 rad`.
- Black bed body keeps the lightweight structured OCC mesh:
  `0.05 mm / 0.80 rad`.
- Each material remains an independent closed, oriented manifold; both are
  grouped as one colored object in the 3MF.
- The exact BRep Boolean, 0.20 mm inlay depth, 1.5 mm guide strokes,
  15-inch circle centerline, portrait/landscape boxes, tag layout, omitted
  magnet knockout and 15.27 mm finished thickness are unchanged.
- Added a regression test that extracts the actual white mesh, counts each
  circular boundary, rejects fewer than 120 vertices or gaps above 3°, and
  bounds the resulting chord sag below 0.065 mm.
- Layout JSON records separate white and black tessellation settings and the
  unchanged exact/material mesh topology results.

## Verification

- `tools.tests.test_integrated_bed`: **6/6 passed**.
- White circle, inner and outer guide radii:
  - 126 unique boundary vertices each;
  - all angular gaps 2.85715°;
  - estimated chord sag `0.058978 mm` inner and `0.059444 mm` outer.
- White mesh: 2,200 vertices, 4,304 triangles; closed oriented manifold;
  signed volume `1,435.481660 mm³` versus exact BRep
  `1,435.630463 mm³` (-0.0104%).
- Black mesh: 39,998 vertices, 79,992 triangles; closed oriented manifold;
  signed volume `1,108,834.835296 mm³` versus exact BRep
  `1,106,543.771051 mm³` (+0.207%).
- Both meshes have zero boundary, non-manifold, winding or degenerate errors.
- Exact BRep closure remains `-0.000002567 mm³`; finished thickness remains
  `15.27 mm`.
- OrcaSlicer `--info`: exit 0, `manifold = yes`, `number_of_facets = 84296`,
  `number_of_parts = 61`, envelope
  `462.184418 x 462.184418 x 15.270000 mm`, reported combined volume
  `1,109,940.25 mm³`.
- Headless Orca slice with the owner's copied RatRig 500/0.4, PETG and
  0.20 mm process presets: exit 0 in **40.5 seconds**, producing
  `plate_1.gcode` of `67,893,232` bytes.
- Released 3MF SHA-256:
  `6e8bb8726b84951f8921acd4da4124820d1d3ac00bca075bfa64874ddf9a0fb5`.
- Documentation index generation and link checks passed.

No physical print or camera decode has been performed.

## Risks and follow-up

- The two material meshes use different tessellation settings. Orca accepts
  and slices the grouped result; the first physical print must still confirm
  circular guide appearance, first-layer color boundaries, wall continuity
  and flushness.
- Slice time is host/cache/settings dependent: observed complete final runs
  were 40.5-53.5 seconds. This is finite but slower than the visually invalid
  all-coarse mesh.
- Confirm the actual 15-inch paper seats against the printed white guide and
  inspect at printer scale rather than relying on a synthetic preview.
- Close/restart Orca and re-import the replacement if the prior all-coarse file
  is already open; open projects retain their old in-memory mesh.

## Files

- `tools/cad/generate_integrated_bed.py`: separate smooth-white and
  structured-body tessellation.
- `tools/tests/test_integrated_bed.py`: circular-boundary smoothness and updated
  mesh/volume assertions; six tests total.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf`:
  released smooth-guide hybrid mesh.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-layout.json`:
  updated mesh parameters, topology, counts and artifact hash.
- `camera-inspection/fiducial-ring/integrated-bed/README.md`, camera/hardware
  current-state documents and engineering log.
- `docs/changes/hardware/2026/2026-12-29-slicer-safe-integrated-bed-mesh.md`:
  superseded all-coarse release boundary.
