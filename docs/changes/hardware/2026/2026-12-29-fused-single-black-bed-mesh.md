---
id: HW-20261229-007
date: 2026-12-29
category: hardware
affected_categories:
  - hardware
status: verified
components:
  - camera-inspection/fiducial-ring/integrated-bed
  - tools/cad/generate_integrated_bed.py
  - tools/cad/compare_integrated_bed_mesh.py
  - tools/tests/test_integrated_bed.py
tags:
  - camera-inspection
  - integrated-bed
  - manifold3d
  - mesh-union
  - roundness
  - orcaslicer
  - 3mf
related:
  - HW-20261229-006
---

# Replace overlapping rim shells with one fused black bed mesh

## Summary

`HW-20261229-006` passed headless `--info` and slicing, but Orca did not handle
its contained black rim overlays as a clean visual/material union. The owner
observed a dark overlap/internal-wall sliver at the perimeter and reported
that Orca did not slice the GUI job.

That release is withdrawn. The final generator now Boolean-unions the
structured black core and smooth rim volumes with `manifold3d` **before
writing the 3MF**. The black mesh is one connected closed manifold shell, not
three overlapping shells.

The white material remains a separate closed mesh because it is the second
print material. Orca reports **61 parts**: 60 white inlay components plus one
black bed.

## Reason

The measured outer roundness was correct in the overlay release, but an
overlapping-shell representation is not an acceptable final manufacturing
mesh even when a particular CLI run returns success. It can create internal
walls, duplicate skins, slivers and inconsistent behavior between headless
and GUI slicing.

The fused representation preserves the same geometry while removing every
internal core/rim interface from the delivered mesh.

## Implementation

- Keep the exact source-derived construction:
  - structured black core `0.05 mm / 0.80 rad`;
  - smooth top/bottom rim geometry `0.02 mm / 0.05 rad`;
  - white inlay/guides `0.02 mm / 0.10 rad`.
- Convert the transformed coarse core and smooth rim triangle meshes to
  `manifold3d.Mesh64` / `Manifold` closed solids.
- Compute one **Manifold Boolean union** before 3MF serialization.
- Fail generation unless:
  - both input solids report `NoError`;
  - the union reports `NoError`;
  - `union.decompose()` has exactly one component.
- Serialize only the union result as the black 3MF mesh. No contained rim shell
  or core/rim interface remains.
- Record `fused_mesh_connected_components = 1` and
  `overlap_shells_removed_by_boolean_union = true` in layout JSON.
- Added `manifold3d` to the generator's documented Python 3.12 dependencies.

The contained-rim construction and exact BRep subset checks are retained as
input validation; they no longer appear as separate shells in the output.

## Geometry and comparison

- Exact source bed diameter/radius: `462.184405138` /
  `231.092202569 mm`.
- Finished thickness: `15.270000 mm`, delta zero.
- Outer rim roundness remains:
  - 308 fused boundary vertices;
  - maximum angular gap `1.4286°`;
  - maximum chord sag / minimum-zone radial error `0.017968 mm`;
  - diametral roundness zone `0.035917 mm`;
  - maximum radius error `+0.000000685 mm`.
- Teeth remain:
  - 720 source and 720 delivered fundamental at `0.5°` pitch;
  - delivered radial profile `0.008525 mm` RMS / `0.073154 mm` maximum
    error against an exact BRep section;
  - zero best-profile cyclic shift.
- White signed-volume mesh error: `-0.01036%`.
- Smooth-rim input mesh error: `-0.01036%`.
- Final fused black mesh volume `1,112,435.843778 mm³` versus exact black BRep
  `1,106,543.771051 mm³`, `+0.53248%`. This is the polygonal approximation of
  the full complex shell, including drive teeth; it is not overlapping-shell
  double counting.
- Exact BRep black + white closure remains `-0.000002567 mm³`.

## Verification

- Manifold ingest:
  - coarse core `NoError`;
  - smooth rims `NoError`;
  - Boolean union `NoError`.
- `union.decompose()` returns **one** component.
- Delivered black mesh:
  - 42,495 vertices, 85,186 triangles;
  - closed, oriented manifold;
  - zero boundary, non-manifold, winding or degenerate errors.
- Delivered white mesh remains 2,200 vertices, 4,304 triangles, closed.
- Total 3MF facets: **89,490**.
- OrcaSlicer `--info`: exit 0, `manifold = yes`, `number_of_parts = 61`,
  envelope `462.184418 x 462.184418 x 15.270000 mm`.
- Headless Orca slice with the owner's copied machine/process/two-filament
  presets: exit 0 in **33.99 seconds**, producing
  `plate_1.gcode` of `69,852,264` bytes.
- `tools.tests.test_integrated_bed`: **9/9 passed**, including one-component
  fused-black assertions, outer-rim roundness, teeth and saved comparison.
- Released 3MF SHA-256:
  `b3bc04b6d4110656c91490f4818486f3cabd1db44df216ef02242223917d3013`.
- Documentation index generation and link checks passed.

No physical print or camera qualification has been performed. The GUI should
be restarted and the corrected file re-imported because open projects retain
the prior in-memory mesh.

## Risks and follow-up

- The fused black shell removes the observed overlap/sliver source. A physical
  slice and print remain required to validate first-layer behavior, outer-rim
  appearance, tooth fit/rotation, thickness and guide placement.
- `manifold3d` is now required by the generator but is not needed by Orca or by
  anyone consuming the 3MF.
- Do not reinstate contained overlay shells or independently extruded internal
  walls as a print deliverable.

## Files

- `tools/cad/generate_integrated_bed.py`: Manifold Boolean union and one-shell
  serialization.
- `tools/cad/compare_integrated_bed_mesh.py`: updated fused-mesh metrics.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf`
  and layout JSON: fused replacement.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-comparison.json`:
  refreshed measurements.
- `tools/tests/test_integrated_bed.py`: fused-shell and precision regressions.
- Integrated-bed README, current-state camera/hardware docs and engineering
  log.
