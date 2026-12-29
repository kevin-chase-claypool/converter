---
id: HW-20261229-006
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: superseded
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/cad/generate_integrated_bed.py
  - tools/cad/compare_integrated_bed_mesh.py
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - integrated-bed
  - roundness
  - gear-teeth
  - precision
  - orcaslicer
  - 3mf
  - verification
related:
  - HW-20261229-003
---

# Restore the round outer bed rim while preserving slicable tooth geometry

> **Superseded by `HW-20261229-007`:** Although the contained rim overlays
> produced the right measured silhouette and CLI exit code, Orca did not union
> the overlapping black shells cleanly. The owner observed a visible
> overlap/internal-wall sliver and the GUI did not slice it. The replacement
> Boolean-unions the coarse core and smooth rims into one connected black
> mesh; the overlay artifact is withdrawn.

## Summary

The owner correctly rejected the delivered black bed silhouette as a visibly
faceted polygon. The white paper-guide circle was round after
`HW-20261229-003`, but the black body still used a coarse angular mesh: the
exact outer BRep circle radius `231.092202569 mm` had been reduced to a
16-gon with 22.5° vertices and **4.4404 mm maximum chord sag**.

The released 3MF now adds the two exact smooth outer rim bands as high-
resolution black overlays:

- top rim: original `Z=4.50-7.77 mm`;
- bottom rim: original `Z=-7.50` to `-5.50 mm`;
- radial band: outer radius `231.092202569 mm`, inner radius
  `230.592202569 mm`;
- rim mesh: `0.02 mm` linear / `0.05 rad` angular.

Each rim is proven by BRep intersection to be wholly contained in the original
black bed body. The overlays therefore change no physical geometry; they only
resolve the already-present circular exterior at print tessellation.

The complex core remains on the lightweight structured mesh. The complete
owner-preset headless slice finishes in **33.7 seconds**.

## Reason

The 720-tooth core is the source of Orca's wall-generation cost. A globally
fine mesh stalled at wall generation; a globally intermediate
`0.05 mm / 0.40 rad` mesh exceeded 90 seconds; topology-preserving quadric
decimation was smooth and closed but also exceeded 90 seconds. Coarsening the
whole bed produced a slicable mesh but faceted the visible outer rims.

Separating exact rim-band volume from the complex core solves both constraints:
the outer silhouette is circular at high resolution, while the expensive
tooth/core surfaces keep the structured mesh topology that Orca handles.

## Implementation

- Generator builds two analytic annular rim solids from the source envelope:
  `R=231.092202569 mm`, wall width `0.50 mm`, over the existing top and bottom
  rim Z ranges.
- Each overlay is intersected with the original black body and must equal the
  whole overlay volume within `0.00001 mm³`; a failed containment check stops
  generation.
- White inlay: unchanged smooth `0.02 mm / 0.10 rad`, 4,304 triangles.
- Black structured core: `0.05 mm / 0.80 rad`, 79,992 triangles.
- Black rim overlays: `0.02 mm / 0.05 rad`, 4,032 triangles.
- Combined black component: 42,014 vertices and 84,024 triangles, three
  closed same-material shells (core plus two contained rim solids).
- Total delivered mesh: 88,328 triangles; white remains a separate material.
- Exact BRep black-plus-white closure remains `-0.000002567 mm³`.
- No Boolean cut, enlarged OD, raised feature or source-geometry substitution
  is used. The rim overlays duplicate only material already inside the core.

## Source comparison

The complete machine-readable result is
`camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-comparison.json`.

### Original Onshape solid

| Property | Exact BRep |
|---|---:|
| Valid solids | 1 |
| Faces | 5,333 |
| X / Y diameter | `462.184405138 mm` |
| Radius | `231.092202569 mm` |
| Z range / thickness | `-7.500` to `+7.770 mm` / `15.270 mm` |
| Volume | `1,107,979.401517 mm³` |
| Surface area | `503,422.095218 mm²` |

### Outer rim roundness and diameter

| Metric | Delivered mesh |
|---|---:|
| Outer rim segments | 252 |
| Angular pitch | `1.4286°` |
| Maximum chord sag / minimum-zone radial error | `0.017968 mm` |
| Diametral roundness zone | `0.035917 mm` |
| Outer vertex radius | `231.092203173 mm` |
| Vertex radius error from source | `+0.000000604 mm` |
| Orca X / Y envelope | `462.184418 mm` / `462.184418 mm` |
| Diameter delta reported by Orca | `+0.000013 mm` |
| Finished Z / thickness error | `15.270000 mm` / `0.000000 mm` |

The rejected coarse rim's 16-gon had `4.4404 mm` sag. The released rim sag is
about 247 times smaller and visually circular at printer scale.

### Drive teeth

Measured from an exact BRep horizontal section at original `Z=-0.23 mm`
(print `Z=8.0 mm`), using 7,200 angular bins (`0.05°`):

| Metric | Exact BRep | Delivered core mesh |
|---|---:|---:|
| Dominant angular harmonic / tooth count | 720 | 720 |
| Tooth pitch | `0.5000°` | `0.5000°` |
| Outer radius minimum | `228.315715 mm` | `228.317502 mm` |
| Outer radius maximum | `229.056118 mm` | `229.056119 mm` |
| Radial tooth depth | `0.740403 mm` | `0.738616 mm` |

- Radial profile error: **0.008525 mm RMS**, **0.073154 mm maximum**.
- Best cyclic profile shift: 0 bins.
- Dominant 720-tooth component dominates the next strongest component by
  **290x** in the source and **517x** in the mesh.
- Tooth count is preserved; the tiny radial profile differences are the
  expected coarse structured-core approximation.

### General precision

- White mesh signed-volume error: `-0.01036%`.
- Black smooth-rim signed-volume error: `-0.01036%`.
- Coarse structured-core signed-volume error: `+0.20705%`; this is the largest
  general-form approximation error and is primarily on the dense tooth/core
  surfaces, not the visible outer diameter or paper guides.
- Exact BRep union closure is within `0.0000026 mm³` of the source.
- Both black and white meshes remain closed, oriented manifolds.

## Printer verification

- OrcaSlicer `--info`: exit 0, `manifold = yes`,
  `number_of_facets = 88328`, `number_of_parts = 63`, envelope
  `462.184418 x 462.184418 x 15.270000 mm`.
- Parts are 60 white components, one black core shell and two black rim
  overlay shells.
- The Orca reported volume double-counts contained rim overlays and is not a
  physical union-volume measurement; exact BRep checks own geometry closure.
- Headless slice with the owner's copied RatRig 500/0.4, two PETG presets and
  selected `0.20 mm` process: exit 0 in **33.72 seconds**, output
  `plate_1.gcode` of `69,847,119` bytes.
- `tools.tests.test_integrated_bed`: **9/9 passed** with Python 3.12,
  including explicit outer-rim roundness and source-comparison assertions.
- Released 3MF SHA-256:
  `aa07e9944fd8fec633100a2e786a3b4b6bd9419c32d65f994e147c2883447904`.
- Documentation index generation and link checks passed.

No physical print or camera decode has been performed.

## Risks and follow-up

- Orca accepts and slices the contained overlays; another slicer should be
  checked for same-material overlap handling before substituting workflows.
- Measure printed rim diameter/roundness, tooth fit/rotation, thickness and
  flushness on the first article. The comparison above is geometric mesh
  verification, not dimensional metrology of plastic.
- As before, restart/re-import the replacement; an open Orca project retains
  its earlier in-memory mesh.

## Files

- `tools/cad/generate_integrated_bed.py`: exact rim overlay construction,
  containment validation, mesh combination and layout reporting.
- `tools/cad/compare_integrated_bed_mesh.py`: BRep/mesh tooth, roundness,
  diameter and precision comparison.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-comparison.json`:
  machine-readable comparison result.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf`
  and layout JSON: replacement release.
- `tools/tests/test_integrated_bed.py`: roundness/comparison regressions.
- Integrated-bed README, camera/hardware current-state docs and engineering
  log.
