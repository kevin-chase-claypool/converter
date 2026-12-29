---
id: HW-20261229-002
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
  - slicing
  - tessellation
  - 3mf
  - diagnosis
related:
  - HW-20261229-001
---

# Replace the integrated-bed tessellation that stalled Orca wall generation

> **Superseded by `HW-20261229-003` for the released mesh:** The coarse
> structured body fixed slicing but also coarsened the white paper circle to a
> 16-sided polygon. The replacement keeps the structured black body and uses a
> separate fine white-guide mesh. The hash, facet counts and two-color slice
> timing below describe the superseded all-coarse mesh.

## Summary

Replaced only the print-mesh tessellation of
`plotter-bed-apriltag-two-color.3mf`. The exact Onshape-derived bed, Boolean
split, flush inlay geometry, materials, source thickness and print orientation
are unchanged.

The initial `0.02 mm / 0.10 rad` mesh had 365,242 black and 4,304 white
triangles. Orca 2.5.0 stopped at **Generating walls, 15%**, became
non-responsive, held about 1.46 GB and continued consuming CPU. The replacement
uses `0.05 mm / 0.80 rad`, producing 79,112 black and 3,424 white triangles.
The complete two-color artifact slices headlessly with the owner's exact
RatRig 500/0.4, PETG and 0.20 mm process presets in **24.5 seconds**.

## Reason

The owner tried to slice the generated bed in Orca and the UI stalled at the
wall-generation progress point. `--info` had already reported the file as
manifold, so the failure was not caught by the load-time topology check.

The failure was reproduced without the GUI using a temporary Orca data
directory and copies of the owner's presets. The identical profile set sliced
the previously proven small two-color ring in 1.5 seconds and the white inlay
alone in about 1 second.

## Diagnosis and rejected approaches

- The original two-material 3MF consumed 149 CPU-seconds and 782 MB in 45
  seconds without completing headlessly.
- Extracting the black body alone reproduced the stall: 169 CPU-seconds,
  793 MB, no result after 45 seconds. The white inlay alone completed.
- Tessellating the uncut Onshape bed at the original tolerance produced
  360,842 triangles and also stalled. This excluded the Boolean cavities,
  coincident material boundary and grouping as the primary trigger. The
  trigger is excessive facet density on the complex source bed under the
  selected fine wall-generation settings.
- `0.10 mm / 0.30 rad` still exceeded a 30-second uncut-bed test.
- `0.20 mm / 0.50 rad` sliced in 28.1 seconds but reduced the reported Y
  envelope from `462.184 mm` to about `461.395 mm` because the coarser tooth
  arcs were asymmetric. It was rejected for final fit geometry.
- `0.05 mm / 0.40 rad` preserved a finer angular bound but the full two-color
  slice exceeded 90 seconds. It was rejected for responsiveness.
- `0.05 mm / 0.60 rad` had coarser Y chord extents (`461.072 mm`) and was
  rejected.
- `0.05 mm / 0.80 rad` retained both full XY extents, reduced the total facet
  count by 77.7%, and completed the complete two-color slice in 24.5 seconds.

No bypass of Orca's geometry checks, temperature guard or invalid-model option
is part of the fix.

## Implementation

- Changed only the final print tessellation in
  `tools/cad/generate_integrated_bed.py`:
  - linear deflection `0.05 mm`, one-eighth of a 0.4 mm nozzle;
  - angular deflection `0.80 rad`;
  - the same exact BRep Booleans and `0.20 mm` inlay depth.
- Regenerated the same stable artifact filename so existing documentation
  links remain valid.
- Updated the layout record, tests, current-state documentation and artifact
  hash. The generator records the external headless two-color slice as passed.
- The old `HW-20261229-001` change note is marked superseded for its mesh hash
  and facet counts; its source and exact-geometry description remains valid.

## Verification

- Exact BRep geometry remains unchanged:
  - source volume `1,107,979.401516688 mm³`;
  - white `1,435.630462705 mm³`;
  - black `1,106,543.771051415 mm³`;
  - black plus white minus source `-0.000002567 mm³`;
  - thickness `15.27 mm`, thickness increase `0 mm`.
- Chosen mesh:
  - white: 1,760 vertices, 3,424 triangles; closed and oriented manifold;
  - black: 39,558 vertices, 79,112 triangles; closed and oriented manifold;
  - both have zero boundary, non-manifold, winding or degenerate errors.
- Mesh-volume approximation relative to exact BRep:
  - white `1,426.472153 mm³`, error about `-0.64%` across the thin,
    disconnected curved inlays;
  - black `1,108,843.844804 mm³`, error about `+0.21%`.
  These are tessellated-volume estimates; the exact BRep closure above remains
  the zero-thickness/zero-material-loss check.
- OrcaSlicer `--info`: exit 0, `manifold = yes`, `number_of_facets = 82536`,
  `number_of_parts = 61`, envelope
  `462.184418 x 462.184418 x 15.270000 mm`, volume `1,109,942.125 mm³`.
- Headless Orca slice with the owner's copied machine, process and two PETG
  filament assignments:
  - exit 0 in 24.5 seconds;
  - generated `plate_1.gcode`, `67,864,580` bytes;
  - same artifact SHA-256 as the final committed file.
- New 3MF SHA-256:
  `ca15504581c749ac9a52277cd674dfac14922f9daf08ab2b87c934a777a84c57`.
- `tools.tests.test_integrated_bed`: **5/5 passed**.
- Documentation index generation and link checks passed.

The GUI process that was already slicing the old in-memory mesh cannot acquire
the replacement automatically. Close/restart Orca and re-import the corrected
3MF before slicing.

## Risks and follow-up

- Headless slicing proves the supplied presets can generate a toolpath; it does
  not prove first-layer adhesion, color ordering, support behavior or physical
  drive fit.
- A `0.05 mm` local chord bound is well below the 0.4 mm nozzle, but the
  complex 720-tooth underside still requires first-article measurement and
  rotation testing before replacing the installed bed.
- Keep the original analytic STEP authority and exact BRep checks. Do not raise
  the mesh deflection further merely to improve speed without repeating both
  envelope and slice qualification.

## Files

- `tools/cad/generate_integrated_bed.py`: slicer-safe mixed tessellation.
- `tools/tests/test_integrated_bed.py`: updated facet counts, bounds and slice
  qualification assertions.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color.3mf`:
  replacement deliverable.
- `camera-inspection/fiducial-ring/integrated-bed/plotter-bed-apriltag-two-color-layout.json`:
  updated mesh counts, tolerances, volume estimates and hash.
- `camera-inspection/fiducial-ring/integrated-bed/README.md` and current-state
  camera/hardware documents: diagnosis, new verification and re-import step.
- `docs/changes/hardware/2026/2026-12-29-integrated-apriltag-bed-inlay.md`:
  superseded-first-mesh boundary.
